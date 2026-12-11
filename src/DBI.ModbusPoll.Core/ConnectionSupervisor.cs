namespace DBI.ModbusPoll.Core;

/// <summary>Manages connection lifecycle and exponential backoff reconnection (1s -> 2s -> 4s ... max 30s).</summary>
public sealed class ConnectionSupervisor : IAsyncDisposable
{
    private readonly ModbusSession _session;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private int _backoffMs = 1000;
    private const int MaxBackoffMs = 30_000;

    public ConnectionSupervisor(ModbusSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public ModbusSession Session => _session;
    public Exception? LastConnectError { get; private set; }
    public bool AutoReconnect { get; set; } = true;

    public event EventHandler<string>? StatusMessage;

    public async Task<bool> ConnectAndMonitorAsync(CancellationToken ct = default)
    {
        await StopMonitoringAsync().ConfigureAwait(false);
        LastConnectError = null;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            await _session.ConnectAsync(ct).ConfigureAwait(false);
            _backoffMs = 1000;
            StatusMessage?.Invoke(this, "Connected");
        }
        catch (Exception ex)
        {
            LastConnectError = ex;
            StatusMessage?.Invoke(this, $"Connect failed: {ex.Message}");
            if (ct.IsCancellationRequested || !AutoReconnect) throw;
        }

        if (AutoReconnect)
        {
            var token = _cts.Token;
            _loopTask = Task.Run(() => MonitorLoopAsync(token), token);
        }

        return LastConnectError is null;
    }

    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(500, ct).ConfigureAwait(false);
                if (_session.IsConnected)
                {
                    _backoffMs = 1000;
                    continue;
                }

                StatusMessage?.Invoke(this, $"Reconnecting in {_backoffMs / 1000}s...");
                await Task.Delay(_backoffMs, ct).ConfigureAwait(false);
                try
                {
                    await _session.ConnectAsync(ct).ConfigureAwait(false);
                    _backoffMs = 1000;
                    StatusMessage?.Invoke(this, "Reconnected");
                }
                catch (Exception ex)
                {
                    StatusMessage?.Invoke(this, $"Reconnect failed: {ex.Message}");
                    _backoffMs = Math.Min(MaxBackoffMs, _backoffMs * 2);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task StopMonitoringAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
            if (_loopTask is not null)
            {
                try { await _loopTask.ConfigureAwait(false); } catch { }
            }
            _cts.Dispose();
            _cts = null;
            _loopTask = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopMonitoringAsync().ConfigureAwait(false);
    }
}
