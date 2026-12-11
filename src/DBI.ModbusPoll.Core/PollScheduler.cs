using System.Collections.Concurrent;
using System.Diagnostics;
using DBI.Drivers.Modbus.Exceptions;

namespace DBI.ModbusPoll.Core;

/// <summary>Independent per-block poll scheduler with jitter, ReadOnce priority, and DisableOnError.</summary>
public sealed class PollScheduler : IAsyncDisposable
{
    private sealed class BlockRunner
    {
        public required PollBlock Block { get; set; }
        public required Func<ModbusSession?> SessionResolver { get; set; }
        public CancellationTokenSource Cts { get; set; } = new();
        public Task? LoopTask { get; set; }
        public long TxCount;
        public long ErrorCount;
        public BlockSnapshot? LastSnapshot;
    }

    private readonly ConcurrentDictionary<string, BlockRunner> _runners = new();
    private readonly Random _jitter = new();

    public event EventHandler<BlockSnapshot>? BlockUpdated;

    public void RegisterOrUpdate(PollBlock block, Func<ModbusSession?> sessionResolver)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(sessionResolver);

        if (_runners.TryGetValue(block.Id, out var existing))
        {
            existing.Block = block;
            existing.SessionResolver = sessionResolver;
            RestartLoop(existing);
            return;
        }

        var runner = new BlockRunner { Block = block, SessionResolver = sessionResolver };
        if (_runners.TryAdd(block.Id, runner))
            RestartLoop(runner);
    }

    public void Unregister(string blockId)
    {
        if (_runners.TryRemove(blockId, out var runner))
        {
            runner.Cts.Cancel();
            runner.Cts.Dispose();
        }
    }

    public BlockSnapshot? GetSnapshot(string blockId)
        => _runners.TryGetValue(blockId, out var runner) ? runner.LastSnapshot : null;

    public void ResetCounters(string blockId)
    {
        if (_runners.TryGetValue(blockId, out var runner))
        {
            Interlocked.Exchange(ref runner.TxCount, 0);
            Interlocked.Exchange(ref runner.ErrorCount, 0);
        }
    }

    public Task<BlockSnapshot?> PollOnceAsync(string blockId)
    {
        if (!_runners.TryGetValue(blockId, out var runner))
            return Task.FromResult<BlockSnapshot?>(null);
        return ExecutePollAsync(runner, once: true, runner.Cts.Token);
    }

    private void RestartLoop(BlockRunner runner)
    {
        runner.Cts.Cancel();
        runner.Cts.Dispose();
        runner.Cts = new CancellationTokenSource();
        var token = runner.Cts.Token;
        runner.LoopTask = Task.Run(() => RunLoopAsync(runner, token), token);
    }

    private async Task RunLoopAsync(BlockRunner runner, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var block = runner.Block;
            if (block.Disabled || block.ScanRateMs <= 0)
            {
                try { await Task.Delay(250, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            var session = runner.SessionResolver();
            if (session is null || !session.IsConnected)
            {
                // Mark existing snapshot stale if previously good
                if (runner.LastSnapshot is { Quality: DataQuality.Good } prev)
                {
                    var stale = new BlockSnapshot
                    {
                        BlockId = block.Id,
                        Timestamp = prev.Timestamp,
                        Registers = prev.Registers,
                        Coils = prev.Coils,
                        Quality = DataQuality.Stale,
                        ErrorMessage = "No Connection",
                        TxCount = Interlocked.Read(ref runner.TxCount),
                        ErrorCount = Interlocked.Read(ref runner.ErrorCount)
                    };
                    runner.LastSnapshot = stale;
                    BlockUpdated?.Invoke(this, stale);
                }
                try { await Task.Delay(300, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            await ExecutePollAsync(runner, once: false, ct).ConfigureAwait(false);

            int baseDelay = Math.Clamp(block.ScanRateMs, 10, 3_600_000);
            int jitterDelta = baseDelay >= 100 ? _jitter.Next(-baseDelay / 20, baseDelay / 20 + 1) : 0;
            try { await Task.Delay(Math.Max(10, baseDelay + jitterDelta), ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task<BlockSnapshot?> ExecutePollAsync(BlockRunner runner, bool once, CancellationToken ct)
    {
        var block = runner.Block;
        var session = runner.SessionResolver();
        if (session is null || !session.IsConnected)
        {
            var noConn = new BlockSnapshot
            {
                BlockId = block.Id,
                Timestamp = DateTimeOffset.UtcNow,
                Registers = runner.LastSnapshot?.Registers ?? [],
                Coils = runner.LastSnapshot?.Coils ?? [],
                Quality = DataQuality.Stale,
                ErrorMessage = "No Connection",
                TxCount = Interlocked.Read(ref runner.TxCount),
                ErrorCount = Interlocked.Read(ref runner.ErrorCount)
            };
            runner.LastSnapshot = noConn;
            BlockUpdated?.Invoke(this, noConn);
            return noConn;
        }

        long tx = Interlocked.Increment(ref runner.TxCount);
        var sw = Stopwatch.StartNew();
        try
        {
            ushort[] regs = [];
            bool[] coils = [];
            switch (block.Function)
            {
                case ModbusFunction.ReadCoils:
                    coils = await session.ReadCoilsAsync(block.SlaveId, block.StartAddress, block.Quantity, once, ct).ConfigureAwait(false);
                    break;
                case ModbusFunction.ReadDiscreteInputs:
                    coils = await session.ReadDiscreteInputsAsync(block.SlaveId, block.StartAddress, block.Quantity, once, ct).ConfigureAwait(false);
                    break;
                case ModbusFunction.ReadHoldingRegisters:
                    regs = await session.ReadHoldingRegistersAsync(block.SlaveId, block.StartAddress, block.Quantity, once, ct).ConfigureAwait(false);
                    break;
                case ModbusFunction.ReadInputRegisters:
                    regs = await session.ReadInputRegistersAsync(block.SlaveId, block.StartAddress, block.Quantity, once, ct).ConfigureAwait(false);
                    break;
                default:
                    regs = await session.ReadHoldingRegistersAsync(block.SlaveId, block.StartAddress, block.Quantity, once, ct).ConfigureAwait(false);
                    break;
            }
            if (ct.IsCancellationRequested) return null;
            sw.Stop();
            var snap = new BlockSnapshot
            {
                BlockId = block.Id,
                Timestamp = DateTimeOffset.UtcNow,
                Registers = regs,
                Coils = coils,
                Quality = DataQuality.Good,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                TxCount = tx,
                ErrorCount = Interlocked.Read(ref runner.ErrorCount)
            };
            runner.LastSnapshot = snap;
            BlockUpdated?.Invoke(this, snap);
            return snap;
        }
        catch (Exception) when (ct.IsCancellationRequested) { return null; }
        catch (ModbusProtocolException pex)
        {
            sw.Stop();
            long errs = Interlocked.Increment(ref runner.ErrorCount);
            if (block.DisableOnError) block.Disabled = true;
            var snap = new BlockSnapshot
            {
                BlockId = block.Id,
                Timestamp = DateTimeOffset.UtcNow,
                Registers = runner.LastSnapshot?.Registers ?? [],
                Coils = runner.LastSnapshot?.Coils ?? [],
                Quality = DataQuality.Exception,
                ExceptionCode = pex.ExceptionCode,
                ErrorMessage = pex.Message,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                TxCount = tx,
                ErrorCount = errs
            };
            runner.LastSnapshot = snap;
            BlockUpdated?.Invoke(this, snap);
            return snap;
        }
        catch (Exception ex)
        {
            sw.Stop();
            long errs = Interlocked.Increment(ref runner.ErrorCount);
            if (block.DisableOnError) block.Disabled = true;
            var snap = new BlockSnapshot
            {
                BlockId = block.Id,
                Timestamp = DateTimeOffset.UtcNow,
                Registers = runner.LastSnapshot?.Registers ?? [],
                Coils = runner.LastSnapshot?.Coils ?? [],
                Quality = ex is TimeoutException or ModbusNoResponseException ? DataQuality.Timeout : DataQuality.Bad,
                ErrorMessage = ex.Message,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                TxCount = tx,
                ErrorCount = errs
            };
            runner.LastSnapshot = snap;
            BlockUpdated?.Invoke(this, snap);
            return snap;
        }
    }

    public async ValueTask DisposeAsync()
    {
        var tasks = new List<Task>();
        foreach (var kv in _runners)
        {
            kv.Value.Cts.Cancel();
            if (kv.Value.LoopTask is not null) tasks.Add(kv.Value.LoopTask);
        }
        try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { }
        foreach (var kv in _runners) kv.Value.Cts.Dispose();
        _runners.Clear();
    }
}
