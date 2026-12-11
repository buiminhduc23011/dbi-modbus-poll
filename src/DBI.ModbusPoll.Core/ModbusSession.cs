using System.Diagnostics;
using System.Text;
using DBI.Drivers.Modbus.Comm;
using DBI.Drivers.Modbus.Exceptions;

namespace DBI.ModbusPoll.Core;

public sealed record DeviceIdentificationResult(
    byte ReadDeviceIdCode,
    byte ConformityLevel,
    bool MoreFollows,
    byte NextObjectId,
    IReadOnlyDictionary<byte, string> Objects);

public sealed record CommEventCounterResult(ushort Status, ushort EventCount);
public sealed record ReportServerIdResult(byte[] RawData, bool RunIndicatorOn, string Text);

public sealed class SessionDiagnostics
{
    public long TxCount { get; internal set; }
    public long RxCount { get; internal set; }
    public long ErrorCount { get; internal set; }
    public long ExceptionCount { get; internal set; }
    public double LastLatencyMs { get; internal set; }
    public string? LastError { get; internal set; }
    public DateTimeOffset? ConnectedSince { get; internal set; }
}

public sealed class ModbusSession : IAsyncDisposable
{
    private readonly IModbusTransportSession _transport;
    private readonly LinkWorker _worker = new();
    private readonly ConnectionProfile? _profile;
    private ConnectionState _state = ConnectionState.Disconnected;

    public ModbusSession(IUnifiedModbusMaster master)
        : this(new UnifiedMasterTransportSession(master), null)
    {
    }

    public ModbusSession(ConnectionProfile profile)
        : this(ModbusTransportFactory.Create(profile), profile)
    {
    }

    public ModbusSession(IModbusTransportSession transport, ConnectionProfile? profile = null)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _profile = profile;
        _transport.Traffic += (_, record) => Traffic?.Invoke(this, record);
    }

    public ConnectionProfile? Profile => _profile;
    public ConnectionState State => _state;
    public bool IsConnected => _transport.IsConnected;
    public SessionDiagnostics Diagnostics { get; } = new();

    public event EventHandler<ConnectionState>? StateChanged;
    public event EventHandler<ModbusTrafficRecord>? Traffic;

    private void SetState(ConnectionState next)
    {
        if (_state == next) return;
        _state = next;
        if (next == ConnectionState.Connected) Diagnostics.ConnectedSince = DateTimeOffset.UtcNow;
        StateChanged?.Invoke(this, next);
    }

    public Task ConnectAsync() => ConnectAsync(default);
    public Task ConnectAsync(CancellationToken ct) => _worker.EnqueueAsync(() =>
    {
        SetState(ConnectionState.Connecting);
        try
        {
            _transport.Connect();
            Diagnostics.LastError = null;
            SetState(ConnectionState.Connected);
            return true;
        }
        catch (Exception ex)
        {
            Diagnostics.LastError = ex.Message;
            SetState(ConnectionState.Error);
            throw;
        }
    }, interactive: true, ct);

    public Task DisconnectAsync() => _worker.EnqueueAsync(() =>
    {
        try { _transport.Disconnect(); }
        finally { SetState(ConnectionState.Disconnected); }
        return true;
    }, interactive: true);

    public Task<bool[]> ReadCoilsAsync(byte unit, uint address, ushort count, bool once = false)
        => ReadCoilsAsync(unit, address, count, once, default);

    public Task<bool[]> ReadCoilsAsync(byte unit, uint address, ushort count, bool once, CancellationToken ct)
        => ExecuteReadAsync(() => _transport.ReadCoils(unit, checked((ushort)address), count), once, ct);

    public Task<bool[]> ReadDiscreteInputsAsync(byte unit, uint address, ushort count, bool once = false)
        => ReadDiscreteInputsAsync(unit, address, count, once, default);

    public Task<bool[]> ReadDiscreteInputsAsync(byte unit, uint address, ushort count, bool once, CancellationToken ct)
        => ExecuteReadAsync(() => _transport.ReadDiscreteInputs(unit, checked((ushort)address), count), once, ct);

    public Task<ushort[]> ReadHoldingRegistersAsync(byte unit, uint address, ushort count, bool once = false)
        => ReadHoldingRegistersAsync(unit, address, count, once, default);

    public Task<ushort[]> ReadHoldingRegistersAsync(byte unit, uint address, ushort count, bool once, CancellationToken ct)
        => ExecuteReadAsync(() => _transport.ReadHoldingRegisters(unit, checked((ushort)address), count), once, ct);

    public Task<ushort[]> ReadInputRegistersAsync(byte unit, uint address, ushort count, bool once = false)
        => ReadInputRegistersAsync(unit, address, count, once, default);

    public Task<ushort[]> ReadInputRegistersAsync(byte unit, uint address, ushort count, bool once, CancellationToken ct)
        => ExecuteReadAsync(() => _transport.ReadInputRegisters(unit, checked((ushort)address), count), once, ct);

    public Task WriteSingleCoilAsync(byte unit, uint address, bool value) => WriteSingleCoilAsync(unit, address, value, default);
    public Task WriteSingleCoilAsync(byte unit, uint address, bool value, CancellationToken ct)
        => ExecuteWriteAsync(() => _transport.WriteSingleCoil(unit, checked((ushort)address), value), unit != 0, ct);

    public Task WriteSingleRegisterAsync(byte unit, uint address, ushort value) => WriteSingleRegisterAsync(unit, address, value, default);
    public Task WriteSingleRegisterAsync(byte unit, uint address, ushort value, CancellationToken ct)
        => ExecuteWriteAsync(() => _transport.WriteSingleRegister(unit, checked((ushort)address), value), unit != 0, ct);

    public Task WriteMultipleCoilsAsync(byte unit, uint address, bool[] values) => WriteMultipleCoilsAsync(unit, address, values, default);
    public Task WriteMultipleCoilsAsync(byte unit, uint address, bool[] values, CancellationToken ct)
        => ExecuteWriteAsync(() => _transport.WriteMultipleCoils(unit, checked((ushort)address), values), unit != 0, ct);

    public Task WriteMultipleRegistersAsync(byte unit, uint address, ushort[] values) => WriteMultipleRegistersAsync(unit, address, values, default);
    public Task WriteMultipleRegistersAsync(byte unit, uint address, ushort[] values, CancellationToken ct)
        => ExecuteWriteAsync(() => _transport.WriteMultipleRegisters(unit, checked((ushort)address), values), unit != 0, ct);

    // Extended Modbus Functions (FC08, FC11, FC17, FC22, FC23, FC43/14)

    public Task<ushort> DiagnosticsAsync(byte unit, ushort subFunction, ushort data)
        => ExecuteReadAsync(() =>
        {
            byte[] pdu = [0x08, (byte)(subFunction >> 8), (byte)(subFunction & 0xFF), (byte)(data >> 8), (byte)(data & 0xFF)];
            byte[] resp = _transport.TransactPdu(unit, pdu);
            ModbusPduCodec.CheckExceptionAndFc(0x08, resp);
            if (resp.Length < 5) throw new ModbusInvalidResponseException("Invalid FC08 response length.");
            return (ushort)((resp[3] << 8) | resp[4]);
        }, once: true);

    public Task<CommEventCounterResult> GetCommEventCounterAsync(byte unit)
        => ExecuteReadAsync(() =>
        {
            byte[] resp = _transport.TransactPdu(unit, [0x0B]);
            ModbusPduCodec.CheckExceptionAndFc(0x0B, resp);
            if (resp.Length < 5) throw new ModbusInvalidResponseException("Invalid FC11 response length.");
            return new CommEventCounterResult((ushort)((resp[1] << 8) | resp[2]), (ushort)((resp[3] << 8) | resp[4]));
        }, once: true);

    public Task<ReportServerIdResult> ReportServerIdAsync(byte unit)
        => ExecuteReadAsync(() =>
        {
            byte[] resp = _transport.TransactPdu(unit, [0x11]);
            ModbusPduCodec.CheckExceptionAndFc(0x11, resp);
            if (resp.Length < 3 || resp.Length != 2 + resp[1])
                throw new ModbusInvalidResponseException("Invalid FC17 response length.");
            byte[] data = resp[2..];
            bool runOn = data.Length > 0 && data[^1] == 0xFF;
            string text = Encoding.ASCII.GetString(data.Select(b => b is >= 32 and <= 126 ? b : (byte)'.').ToArray());
            return new ReportServerIdResult(data, runOn, text);
        }, once: true);

    public Task MaskWriteRegisterAsync(byte unit, ushort address, ushort andMask, ushort orMask)
        => ExecuteWriteAsync(() =>
        {
            byte[] resp = _transport.TransactPdu(unit, ModbusPduCodec.BuildMaskWriteRegisterPdu(address, andMask, orMask), expectResponse: unit != 0);
            if (unit != 0) ModbusPduCodec.CheckExceptionAndFc(0x16, resp);
        }, unit != 0);

    public Task<ushort[]> ReadWriteMultipleRegistersAsync(byte unit, ushort readAddress, ushort readCount, ushort writeAddress, ushort[] writeValues)
        => ExecuteWriteWithResultAsync(() =>
        {
            ModbusAddress.ValidateRange(ModbusFunction.ReadHoldingRegisters, readAddress, readCount);
            if (writeValues.Length is < 1 or > 121)
                throw new ArgumentOutOfRangeException(nameof(writeValues), "FC23 write count must be 1..121.");
            byte[] resp = _transport.TransactPdu(unit, ModbusPduCodec.BuildReadWriteMultipleRegistersPdu(readAddress, readCount, writeAddress, writeValues));
            return ModbusPduCodec.ParseRegistersPdu(0x17, resp, readCount);
        });

    public Task<DeviceIdentificationResult> ReadDeviceIdentificationAsync(byte unit, byte readDeviceIdCode = 1, byte objectId = 0)
        => ExecuteReadAsync(() =>
        {
            byte[] resp = _transport.TransactPdu(unit, [0x2B, 0x0E, readDeviceIdCode, objectId]);
            ModbusPduCodec.CheckExceptionAndFc(0x2B, resp);
            if (resp.Length < 7 || resp[1] != 0x0E)
                throw new ModbusInvalidResponseException("Invalid FC43/14 response.");
            byte conformity = resp[3];
            bool more = resp[4] != 0;
            byte nextId = resp[5];
            int count = resp[6];
            var objects = new Dictionary<byte, string>();
            int offset = 7;
            for (int i = 0; i < count; i++)
            {
                if (offset + 2 > resp.Length || offset + 2 + resp[offset + 1] > resp.Length)
                    throw new ModbusInvalidResponseException("Invalid FC43/14 object.");
                byte id = resp[offset];
                int len = resp[offset + 1];
                objects[id] = Encoding.ASCII.GetString(resp, offset + 2, len);
                offset += 2 + len;
            }
            return new DeviceIdentificationResult(readDeviceIdCode, conformity, more, nextId, objects);
        }, once: true);

    public Task<byte[]> TransactPduAsync(byte unit, byte[] pdu, bool expectResponse = true)
        => ExecuteWriteWithResultAsync(() => _transport.TransactPdu(unit, pdu, expectResponse), expectResponse);

    public Task<byte[]> TransactRawAsync(byte[] adu, bool expectResponse = true)
        => ExecuteWriteWithResultAsync(() => _transport.TransactRaw(adu, expectResponse), expectResponse);

    private Task<T> ExecuteReadAsync<T>(Func<T> op, bool once, CancellationToken ct = default)
    {
        int retries = Math.Clamp(_profile?.Retries ?? 0, 0, 3);
        return _worker.EnqueueAsync(() =>
        {
            Exception? last = null;
            for (int attempt = 0; attempt <= retries; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                var sw = Stopwatch.StartNew();
                Diagnostics.TxCount++;
                try
                {
                    T result = op();
                    sw.Stop();
                    Diagnostics.RxCount++;
                    Diagnostics.LastLatencyMs = sw.Elapsed.TotalMilliseconds;
                    Diagnostics.LastError = null;
                    if (_state != ConnectionState.Connected) SetState(ConnectionState.Connected);
                    return result;
                }
                catch (ModbusProtocolException pex)
                {
                    sw.Stop();
                    Diagnostics.ErrorCount++;
                    Diagnostics.ExceptionCount++;
                    Diagnostics.LastLatencyMs = sw.Elapsed.TotalMilliseconds;
                    Diagnostics.LastError = pex.Message;
                    throw; // Never retry protocol exceptions
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    Diagnostics.ErrorCount++;
                    Diagnostics.LastLatencyMs = sw.Elapsed.TotalMilliseconds;
                    Diagnostics.LastError = ex.Message;
                    last = ex;
                    if (!_transport.IsConnected) SetState(ConnectionState.Error);
                }
            }
            throw last!;
        }, interactive: once, ct);
    }

    private Task ExecuteWriteAsync(Action op, bool expectResponse = true, CancellationToken ct = default) => ExecuteWriteWithResultAsync(() => { op(); return true; }, expectResponse, ct);

    private Task<T> ExecuteWriteWithResultAsync<T>(Func<T> op, bool expectResponse = true, CancellationToken ct = default)
    {
        // Never auto-retry writes
        return _worker.EnqueueAsync(() =>
        {
            var sw = Stopwatch.StartNew();
            Diagnostics.TxCount++;
            try
            {
                T result = op();
                sw.Stop();
                if (expectResponse) Diagnostics.RxCount++;
                Diagnostics.LastLatencyMs = sw.Elapsed.TotalMilliseconds;
                Diagnostics.LastError = null;
                return result;
            }
            catch (ModbusProtocolException pex)
            {
                sw.Stop();
                Diagnostics.ErrorCount++;
                Diagnostics.ExceptionCount++;
                Diagnostics.LastError = pex.Message;
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                Diagnostics.ErrorCount++;
                Diagnostics.LastError = ex.Message;
                if (!_transport.IsConnected) SetState(ConnectionState.Error);
                throw;
            }
        }, interactive: true, ct);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _worker.EnqueueAsync(() => { _transport.Disconnect(); return true; }, interactive: true).ConfigureAwait(false);
        }
        catch { }
        await _worker.DisposeAsync().ConfigureAwait(false);
        _transport.Dispose();
        SetState(ConnectionState.Disconnected);
    }
}
