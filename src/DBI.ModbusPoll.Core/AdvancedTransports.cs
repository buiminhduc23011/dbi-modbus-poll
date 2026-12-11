using System.Diagnostics;
using System.IO.Ports;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DBI.Drivers.Modbus.ASCII;
using DBI.Drivers.Modbus.Comm;
using DBI.Drivers.Modbus.Exceptions;
using DBI.Drivers.Modbus.RTU;
using DBI.Drivers.Modbus.TCP;

namespace DBI.ModbusPoll.Core;

public static class ModbusCrcAndLrc
{
    public static ushort ComputeCrc16(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        for (int i = 0; i < data.Length; i++)
        {
            crc ^= data[i];
            for (int bit = 0; bit < 8; bit++)
            {
                bool lsb = (crc & 0x0001) != 0;
                crc >>= 1;
                if (lsb) crc ^= 0xA001;
            }
        }
        return crc;
    }

    public static byte[] AppendCrc16(ReadOnlySpan<byte> payload)
    {
        ushort crc = ComputeCrc16(payload);
        byte[] frame = new byte[payload.Length + 2];
        payload.CopyTo(frame);
        frame[^2] = (byte)(crc & 0xFF);
        frame[^1] = (byte)(crc >> 8);
        return frame;
    }

    public static bool VerifyCrc16(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < 4) return false;
        ushort expected = ComputeCrc16(frame[..^2]);
        ushort actual = (ushort)(frame[^2] | (frame[^1] << 8));
        return expected == actual;
    }

    public static byte ComputeLrc(ReadOnlySpan<byte> data)
    {
        int sum = 0;
        foreach (byte b in data) sum += b;
        return (byte)(-sum & 0xFF);
    }

    public static string BuildAsciiFrame(ReadOnlySpan<byte> payload)
    {
        byte lrc = ComputeLrc(payload);
        var sb = new StringBuilder(payload.Length * 2 + 5);
        sb.Append(':');
        foreach (byte b in payload) sb.Append(b.ToString("X2"));
        sb.Append(lrc.ToString("X2"));
        sb.Append("\r\n");
        return sb.ToString();
    }

    public static byte[] ParseAsciiFrame(string frame)
    {
        string trimmed = frame.TrimEnd('\r', '\n');
        if (!trimmed.StartsWith(':') || trimmed.Length < 7 || trimmed.Length % 2 != 1)
            throw new ModbusInvalidResponseException("Invalid ASCII frame format.");
        byte[] bytes = Convert.FromHexString(trimmed[1..]);
        int sum = 0;
        foreach (byte b in bytes) sum += b;
        if ((sum & 0xFF) != 0)
            throw new ModbusInvalidResponseException("ASCII LRC verification failed.");
        return bytes[..^1];
    }

    public static byte[] ParseHexBytes(string text)
    {
        var tokens = new List<byte>();
        foreach (string rawLine in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            int comment = rawLine.IndexOf("//", StringComparison.Ordinal);
            string line = (comment >= 0 ? rawLine[..comment] : rawLine).Trim();
            if (line.Length == 0) continue;

            string cleaned = line.Replace("0x", "", StringComparison.OrdinalIgnoreCase)
                                 .Replace(",", " ")
                                 .Replace("-", " ");
            string[] parts = cleaned.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                if (part.Length <= 2)
                {
                    tokens.Add(Convert.ToByte(part, 16));
                }
                else if (part.Length % 2 == 0)
                {
                    tokens.AddRange(Convert.FromHexString(part));
                }
                else
                {
                    throw new FormatException($"Invalid hex token '{part}'.");
                }
            }
        }
        return [.. tokens];
    }

    public static string FormatHexBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return string.Empty;
        return BitConverter.ToString(bytes.ToArray()).Replace('-', ' ');
    }
}

public interface IModbusTransportSession : IDisposable
{
    bool IsConnected { get; }
    event EventHandler<ModbusTrafficRecord>? Traffic;

    void Connect();
    void Disconnect();

    bool[] ReadCoils(byte unitId, ushort address, ushort quantity);
    bool[] ReadDiscreteInputs(byte unitId, ushort address, ushort quantity);
    ushort[] ReadHoldingRegisters(byte unitId, ushort address, ushort quantity);
    ushort[] ReadInputRegisters(byte unitId, ushort address, ushort quantity);

    void WriteSingleCoil(byte unitId, ushort address, bool value);
    void WriteSingleRegister(byte unitId, ushort address, ushort value);
    void WriteMultipleCoils(byte unitId, ushort address, bool[] values);
    void WriteMultipleRegisters(byte unitId, ushort address, ushort[] values);

    byte[] TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true);
    byte[] TransactRaw(byte[] adu, bool expectResponse = true);
}

public static class ModbusPduCodec
{
    public static byte[] BuildReadPdu(byte fc, ushort address, ushort quantity) =>
        [fc, (byte)(address >> 8), (byte)(address & 0xFF), (byte)(quantity >> 8), (byte)(quantity & 0xFF)];

    public static byte[] BuildWriteSingleCoilPdu(ushort address, bool value) =>
        [0x05, (byte)(address >> 8), (byte)(address & 0xFF), (byte)(value ? 0xFF : 0x00), 0x00];

    public static byte[] BuildWriteSingleRegisterPdu(ushort address, ushort value) =>
        [0x06, (byte)(address >> 8), (byte)(address & 0xFF), (byte)(value >> 8), (byte)(value & 0xFF)];

    public static byte[] BuildWriteMultipleCoilsPdu(ushort address, bool[] values)
    {
        int byteCount = (values.Length + 7) / 8;
        byte[] pdu = new byte[6 + byteCount];
        pdu[0] = 0x0F;
        pdu[1] = (byte)(address >> 8);
        pdu[2] = (byte)(address & 0xFF);
        pdu[3] = (byte)(values.Length >> 8);
        pdu[4] = (byte)(values.Length & 0xFF);
        pdu[5] = (byte)byteCount;
        for (int i = 0; i < values.Length; i++)
            if (values[i]) pdu[6 + i / 8] |= (byte)(1 << (i % 8));
        return pdu;
    }

    public static byte[] BuildWriteMultipleRegistersPdu(ushort address, ushort[] values)
    {
        int byteCount = values.Length * 2;
        byte[] pdu = new byte[6 + byteCount];
        pdu[0] = 0x10;
        pdu[1] = (byte)(address >> 8);
        pdu[2] = (byte)(address & 0xFF);
        pdu[3] = (byte)(values.Length >> 8);
        pdu[4] = (byte)(values.Length & 0xFF);
        pdu[5] = (byte)byteCount;
        for (int i = 0; i < values.Length; i++)
        {
            pdu[6 + 2 * i] = (byte)(values[i] >> 8);
            pdu[7 + 2 * i] = (byte)(values[i] & 0xFF);
        }
        return pdu;
    }

    public static byte[] BuildMaskWriteRegisterPdu(ushort address, ushort andMask, ushort orMask) =>
        [0x16, (byte)(address >> 8), (byte)(address & 0xFF), (byte)(andMask >> 8), (byte)(andMask & 0xFF), (byte)(orMask >> 8), (byte)(orMask & 0xFF)];

    public static byte[] BuildReadWriteMultipleRegistersPdu(ushort readAddress, ushort readCount, ushort writeAddress, ushort[] writeValues)
    {
        int byteCount = writeValues.Length * 2;
        byte[] pdu = new byte[10 + byteCount];
        pdu[0] = 0x17;
        pdu[1] = (byte)(readAddress >> 8);
        pdu[2] = (byte)(readAddress & 0xFF);
        pdu[3] = (byte)(readCount >> 8);
        pdu[4] = (byte)(readCount & 0xFF);
        pdu[5] = (byte)(writeAddress >> 8);
        pdu[6] = (byte)(writeAddress & 0xFF);
        pdu[7] = (byte)(writeValues.Length >> 8);
        pdu[8] = (byte)(writeValues.Length & 0xFF);
        pdu[9] = (byte)byteCount;
        for (int i = 0; i < writeValues.Length; i++)
        {
            pdu[10 + 2 * i] = (byte)(writeValues[i] >> 8);
            pdu[11 + 2 * i] = (byte)(writeValues[i] & 0xFF);
        }
        return pdu;
    }

    public static ushort[] ParseRegistersPdu(byte expectedFc, byte[] pdu, ushort quantity)
    {
        CheckExceptionAndFc(expectedFc, pdu);
        int expectedBytes = quantity * 2;
        if (pdu.Length != 2 + expectedBytes || pdu[1] != expectedBytes)
            throw new ModbusInvalidResponseException($"Invalid register byte count. Expected {expectedBytes}, got {(pdu.Length > 1 ? pdu[1] : -1)}.");
        ushort[] result = new ushort[quantity];
        for (int i = 0; i < quantity; i++)
            result[i] = (ushort)((pdu[2 + 2 * i] << 8) | pdu[3 + 2 * i]);
        return result;
    }

    public static bool[] ParseCoilsPdu(byte expectedFc, byte[] pdu, ushort quantity)
    {
        CheckExceptionAndFc(expectedFc, pdu);
        int expectedBytes = (quantity + 7) / 8;
        if (pdu.Length != 2 + expectedBytes || pdu[1] != expectedBytes)
            throw new ModbusInvalidResponseException($"Invalid coil byte count. Expected {expectedBytes}, got {(pdu.Length > 1 ? pdu[1] : -1)}.");
        bool[] result = new bool[quantity];
        for (int i = 0; i < quantity; i++)
            result[i] = (pdu[2 + i / 8] & (1 << (i % 8))) != 0;
        return result;
    }

    public static void CheckExceptionAndFc(byte expectedFc, byte[] pdu)
    {
        if (pdu.Length < 2) throw new ModbusInvalidResponseException("PDU too short.");
        if (pdu[0] == (expectedFc | 0x80))
            throw new ModbusProtocolException(expectedFc, pdu[1]);
        if (pdu[0] != expectedFc)
            throw new ModbusInvalidResponseException($"Unexpected function code 0x{pdu[0]:X2}, expected 0x{expectedFc:X2}.");
    }
}

public abstract class PduTransportSessionBase : IModbusTransportSession
{
    public abstract bool IsConnected { get; }
    public event EventHandler<ModbusTrafficRecord>? Traffic;

    protected void EmitTraffic(bool isTx, byte[] frame, string transport, TimeSpan elapsed, string? decoded = null, string? error = null)
        => Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, isTx, (byte[])frame.Clone(), transport, elapsed, decoded, error));

    public abstract void Connect();
    public abstract void Disconnect();
    public abstract byte[] TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true);
    public abstract byte[] TransactRaw(byte[] adu, bool expectResponse = true);

    public virtual bool[] ReadCoils(byte unitId, ushort address, ushort quantity)
    {
        ModbusAddress.ValidateRange(ModbusFunction.ReadCoils, address, quantity);
        return ModbusPduCodec.ParseCoilsPdu(0x01, TransactPdu(unitId, ModbusPduCodec.BuildReadPdu(0x01, address, quantity)), quantity);
    }

    public virtual bool[] ReadDiscreteInputs(byte unitId, ushort address, ushort quantity)
    {
        ModbusAddress.ValidateRange(ModbusFunction.ReadDiscreteInputs, address, quantity);
        return ModbusPduCodec.ParseCoilsPdu(0x02, TransactPdu(unitId, ModbusPduCodec.BuildReadPdu(0x02, address, quantity)), quantity);
    }

    public virtual ushort[] ReadHoldingRegisters(byte unitId, ushort address, ushort quantity)
    {
        ModbusAddress.ValidateRange(ModbusFunction.ReadHoldingRegisters, address, quantity);
        return ModbusPduCodec.ParseRegistersPdu(0x03, TransactPdu(unitId, ModbusPduCodec.BuildReadPdu(0x03, address, quantity)), quantity);
    }

    public virtual ushort[] ReadInputRegisters(byte unitId, ushort address, ushort quantity)
    {
        ModbusAddress.ValidateRange(ModbusFunction.ReadInputRegisters, address, quantity);
        return ModbusPduCodec.ParseRegistersPdu(0x04, TransactPdu(unitId, ModbusPduCodec.BuildReadPdu(0x04, address, quantity)), quantity);
    }

    public virtual void WriteSingleCoil(byte unitId, ushort address, bool value)
    {
        var resp = TransactPdu(unitId, ModbusPduCodec.BuildWriteSingleCoilPdu(address, value), expectResponse: unitId != 0);
        if (unitId != 0) ModbusPduCodec.CheckExceptionAndFc(0x05, resp);
    }

    public virtual void WriteSingleRegister(byte unitId, ushort address, ushort value)
    {
        var resp = TransactPdu(unitId, ModbusPduCodec.BuildWriteSingleRegisterPdu(address, value), expectResponse: unitId != 0);
        if (unitId != 0) ModbusPduCodec.CheckExceptionAndFc(0x06, resp);
    }

    public virtual void WriteMultipleCoils(byte unitId, ushort address, bool[] values)
    {
        ModbusAddress.ValidateRange(ModbusFunction.WriteMultipleCoils, address, values.Length);
        var resp = TransactPdu(unitId, ModbusPduCodec.BuildWriteMultipleCoilsPdu(address, values), expectResponse: unitId != 0);
        if (unitId != 0) ModbusPduCodec.CheckExceptionAndFc(0x0F, resp);
    }

    public virtual void WriteMultipleRegisters(byte unitId, ushort address, ushort[] values)
    {
        ModbusAddress.ValidateRange(ModbusFunction.WriteMultipleRegisters, address, values.Length);
        var resp = TransactPdu(unitId, ModbusPduCodec.BuildWriteMultipleRegistersPdu(address, values), expectResponse: unitId != 0);
        if (unitId != 0) ModbusPduCodec.CheckExceptionAndFc(0x10, resp);
    }

    public virtual void Dispose() => Disconnect();
}

/// <summary>Wraps DBI.Drivers.Modbus IUnifiedModbusMaster (ModbusTCPMaster, ModbusRTUMaster, ModbusASCIIMaster).</summary>
public sealed class UnifiedMasterTransportSession : PduTransportSessionBase
{
    private readonly IUnifiedModbusMaster _master;
    private readonly string _transportName;

    public UnifiedMasterTransportSession(IUnifiedModbusMaster master, string transportName = "Driver")
    {
        _master = master ?? throw new ArgumentNullException(nameof(master));
        _transportName = transportName;
        void Forward(object? sender, ModbusTrafficEventArgs e) =>
            EmitTraffic(e.IsTransmit, e.Data, _transportName, e.Elapsed, error: e.Error?.Message);
        if (_master is ModbusTCPMaster tcp) tcp.Traffic += Forward;
        if (_master is ModbusRTUMaster rtu) rtu.Traffic += Forward;
        if (_master is ModbusASCIIMaster ascii) ascii.Traffic += Forward;
    }

    public override bool IsConnected => _master.IsConnected;
    public override void Connect() => _master.Connect();
    public override void Disconnect() => _master.Disconnect();

    public override bool[] ReadCoils(byte unitId, ushort address, ushort quantity)
        => ExecuteWithTraffic(unitId, 0x01, () => _master.ReadCoils(unitId, address, quantity));

    public override bool[] ReadDiscreteInputs(byte unitId, ushort address, ushort quantity)
        => ExecuteWithTraffic(unitId, 0x02, () => _master.ReadDiscreteInputs(unitId, address, quantity));

    public override ushort[] ReadHoldingRegisters(byte unitId, ushort address, ushort quantity)
        => ExecuteWithTraffic(unitId, 0x03, () => _master.ReadHoldingRegisters(unitId, address, quantity));

    public override ushort[] ReadInputRegisters(byte unitId, ushort address, ushort quantity)
        => ExecuteWithTraffic(unitId, 0x04, () => _master.ReadInputRegisters(unitId, address, quantity));

    public override void WriteSingleCoil(byte unitId, ushort address, bool value)
    {
        if (unitId == 0) base.WriteSingleCoil(unitId, address, value);
        else ExecuteWithTraffic(unitId, 0x05, () => { _master.WriteSingleCoil(unitId, address, value); return true; });
    }

    public override void WriteSingleRegister(byte unitId, ushort address, ushort value)
    {
        if (unitId == 0) base.WriteSingleRegister(unitId, address, value);
        else ExecuteWithTraffic(unitId, 0x06, () => { _master.WriteSingleRegister(unitId, address, value); return true; });
    }

    public override void WriteMultipleCoils(byte unitId, ushort address, bool[] values)
    {
        if (unitId == 0) base.WriteMultipleCoils(unitId, address, values);
        else ExecuteWithTraffic(unitId, 0x0F, () => { _master.WriteMultipleCoils(unitId, address, values); return true; });
    }

    public override void WriteMultipleRegisters(byte unitId, ushort address, ushort[] values)
    {
        if (unitId == 0) base.WriteMultipleRegisters(unitId, address, values);
        else ExecuteWithTraffic(unitId, 0x10, () => { _master.WriteMultipleRegisters(unitId, address, values); return true; });
    }

    public override byte[] TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true)
    {
        if (_master is ModbusTCPMaster tcp)
            return tcp.TransactPdu(unitId, pdu, expectResponse);
        if (_master is ModbusRTUMaster rtu) return rtu.TransactPdu(unitId, pdu, expectResponse);
        if (_master is ModbusASCIIMaster ascii) return ascii.TransactPdu(unitId, pdu, expectResponse);
        throw new NotSupportedException($"Raw PDU transaction is not supported directly on {_master.GetType().Name}.");
    }

    public override byte[] TransactRaw(byte[] adu, bool expectResponse = true)
    {
        if (_master is ModbusTCPMaster tcp)
            return tcp.TransactAdu(adu, expectResponse);
        if (_master is ModbusRTUMaster rtu) return rtu.TransactAdu(adu, expectResponse);
        if (_master is ModbusASCIIMaster ascii) return ascii.TransactAdu(adu, expectResponse);
        throw new NotSupportedException($"Raw ADU transaction is not supported directly on {_master.GetType().Name}.");
    }

    private T ExecuteWithTraffic<T>(byte unitId, byte fc, Func<T> action)
    {
        // Built-in masters report wire frames. Other injected master implementations only expose operations.
        if (_master is ModbusTCPMaster or ModbusRTUMaster or ModbusASCIIMaster)
            return action();

        var sw = Stopwatch.StartNew();
        EmitTraffic(true, [unitId, fc], _transportName, TimeSpan.Zero, $"Synthetic summary: Unit {unitId} FC{fc:D2}");
        try
        {
            T res = action();
            sw.Stop();
            EmitTraffic(false, [unitId, fc], _transportName, sw.Elapsed, $"Synthetic summary: OK ({sw.ElapsedMilliseconds} ms)");
            return res;
        }
        catch (Exception ex)
        {
            sw.Stop();
            EmitTraffic(false, [unitId, (byte)(fc | 0x80)], _transportName, sw.Elapsed, error: ex.Message);
            throw;
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        if (_master is IDisposable d) d.Dispose();
    }
}

/// <summary>Modbus UDP, RTU-over-UDP, and ASCII-over-UDP transport.</summary>
public sealed class ModbusUdpTransportSession : PduTransportSessionBase
{
    private readonly ConnectionProfile _profile;
    private UdpClient? _client;
    private ushort _tid;

    public ModbusUdpTransportSession(ConnectionProfile profile) => _profile = profile;

    public override bool IsConnected => _client is not null;

    public override void Connect()
    {
        Disconnect();
        _client = new UdpClient();
        _client.Client.ReceiveTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
        _client.Client.SendTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
        _client.Connect(_profile.Host, _profile.Port);
    }

    public override void Disconnect()
    {
        _client?.Dispose();
        _client = null;
    }

    public override byte[] TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true)
    {
        byte[] adu = _profile.Transport switch
        {
            ModbusTransportType.RtuOverUdp => BuildRtuAdu(unitId, pdu),
            ModbusTransportType.AsciiOverUdp => Encoding.ASCII.GetBytes(ModbusCrcAndLrc.BuildAsciiFrame([unitId, .. pdu])),
            _ => BuildMbapAdu(unitId, pdu, out _)
        };
        byte[] resp = TransactRaw(adu, expectResponse);
        if (!expectResponse) return [];

        return _profile.Transport switch
        {
            ModbusTransportType.RtuOverUdp => UnwrapRtu(unitId, resp),
            ModbusTransportType.AsciiOverUdp => UnwrapAscii(unitId, resp),
            _ => UnwrapMbap(adu, unitId, resp)
        };
    }

    public override byte[] TransactRaw(byte[] adu, bool expectResponse = true)
    {
        if (_client is null) throw new InvalidOperationException("UDP session is not connected.");
        var sw = Stopwatch.StartNew();
        EmitTraffic(true, adu, _profile.Transport.ToString(), TimeSpan.Zero);
        _client.Send(adu, adu.Length);
        if (!expectResponse) return [];

        IPEndPoint remote = new(IPAddress.Any, 0);
        try
        {
            byte[] resp = _client.Receive(ref remote);
            sw.Stop();
            EmitTraffic(false, resp, _profile.Transport.ToString(), sw.Elapsed);
            return resp;
        }
        catch (SocketException ex)
        {
            sw.Stop();
            EmitTraffic(false, [], _profile.Transport.ToString(), sw.Elapsed, error: ex.Message);
            throw new ModbusNoResponseException($"UDP receive timeout: {ex.Message}");
        }
    }

    private byte[] BuildMbapAdu(byte unitId, byte[] pdu, out ushort tid)
    {
        tid = ++_tid;
        int len = pdu.Length + 1;
        byte[] adu = new byte[7 + pdu.Length];
        adu[0] = (byte)(tid >> 8);
        adu[1] = (byte)(tid & 0xFF);
        adu[2] = 0;
        adu[3] = 0;
        adu[4] = (byte)(len >> 8);
        adu[5] = (byte)(len & 0xFF);
        adu[6] = unitId;
        Buffer.BlockCopy(pdu, 0, adu, 7, pdu.Length);
        return adu;
    }

    private static byte[] BuildRtuAdu(byte unitId, byte[] pdu)
    {
        byte[] payload = new byte[1 + pdu.Length];
        payload[0] = unitId;
        Buffer.BlockCopy(pdu, 0, payload, 1, pdu.Length);
        return ModbusCrcAndLrc.AppendCrc16(payload);
    }

    private static byte[] UnwrapMbap(byte[] req, byte unitId, byte[] resp)
    {
        if (resp.Length < 8) throw new ModbusInvalidResponseException("UDP MBAP response too short.");
        if (resp[0] != req[0] || resp[1] != req[1]) throw new ModbusInvalidResponseException("Transaction ID mismatch.");
        if (resp[6] != unitId) throw new ModbusInvalidResponseException("Unit ID mismatch.");
        return resp[7..];
    }

    private static byte[] UnwrapRtu(byte unitId, byte[] resp)
    {
        if (!ModbusCrcAndLrc.VerifyCrc16(resp)) throw new ModbusInvalidResponseException("RTU CRC mismatch.");
        if (resp[0] != unitId) throw new ModbusInvalidResponseException("Unit ID mismatch.");
        return resp[1..^2];
    }

    private static byte[] UnwrapAscii(byte unitId, byte[] resp)
    {
        byte[] payload = ModbusCrcAndLrc.ParseAsciiFrame(Encoding.ASCII.GetString(resp));
        if (payload.Length < 2 || payload[0] != unitId) throw new ModbusInvalidResponseException("ASCII Unit ID mismatch.");
        return payload[1..];
    }
}

/// <summary>Supports RTU-over-TCP, ASCII-over-TCP, and Modbus/TCP Security (TLS 1.2/1.3).</summary>
public sealed class ModbusStreamTransportSession : PduTransportSessionBase
{
    private readonly ConnectionProfile _profile;
    private TcpClient? _client;
    private Stream? _stream;
    private ushort _tid;

    public ModbusStreamTransportSession(ConnectionProfile profile) => _profile = profile;

    public override bool IsConnected => _client is { Connected: true } && _stream is not null;

    public override void Connect()
    {
        Disconnect();
        var client = new TcpClient();
        client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, _profile.KeepAlive);
        var connectTask = client.ConnectAsync(_profile.Host, _profile.Port);
        if (!connectTask.Wait(Math.Max(100, _profile.ConnectTimeoutMs)))
        {
            client.Dispose();
            throw new TimeoutException($"Connect timeout ({_profile.ConnectTimeoutMs} ms) to {_profile.Host}:{_profile.Port}.");
        }
        client.ReceiveTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
        client.SendTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
        Stream stream = client.GetStream();

        if (_profile.Transport == ModbusTransportType.TcpTls)
        {
            var ssl = new SslStream(stream, false, (_, _, _, errors) =>
                errors == SslPolicyErrors.None || _profile.AllowInsecureTls);
            var certs = new X509CertificateCollection();
            if (!string.IsNullOrWhiteSpace(_profile.ClientCertificatePath) && File.Exists(_profile.ClientCertificatePath))
                certs.Add(new X509Certificate2(_profile.ClientCertificatePath, _profile.ClientCertificatePassword));
            ssl.AuthenticateAsClient(
                string.IsNullOrWhiteSpace(_profile.TlsTargetHost) ? _profile.Host : _profile.TlsTargetHost,
                certs,
                SslProtocols.Tls12 | SslProtocols.Tls13,
                checkCertificateRevocation: false);
            ssl.ReadTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
            ssl.WriteTimeout = Math.Max(50, _profile.ResponseTimeoutMs);
            stream = ssl;
        }

        _client = client;
        _stream = stream;
    }

    public override void Disconnect()
    {
        try { _stream?.Dispose(); } catch { }
        try { _client?.Dispose(); } catch { }
        _stream = null;
        _client = null;
    }

    public override byte[] TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true)
    {
        byte[] adu = _profile.Transport switch
        {
            ModbusTransportType.RtuOverTcp => ModbusCrcAndLrc.AppendCrc16([unitId, .. pdu]),
            ModbusTransportType.AsciiOverTcp => Encoding.ASCII.GetBytes(ModbusCrcAndLrc.BuildAsciiFrame([unitId, .. pdu])),
            _ => BuildMbap(unitId, pdu)
        };
        byte[] resp = TransactRaw(adu, expectResponse);
        if (!expectResponse) return [];

        return _profile.Transport switch
        {
            ModbusTransportType.RtuOverTcp => UnwrapRtu(unitId, resp),
            ModbusTransportType.AsciiOverTcp => UnwrapAscii(unitId, resp),
            _ => UnwrapMbap(adu, unitId, resp)
        };
    }

    public override byte[] TransactRaw(byte[] adu, bool expectResponse = true)
    {
        if (_stream is null) throw new InvalidOperationException("Stream session is not connected.");
        var sw = Stopwatch.StartNew();
        EmitTraffic(true, adu, _profile.Transport.ToString(), TimeSpan.Zero);
        try
        {
            _stream.Write(adu, 0, adu.Length);
            _stream.Flush();
            if (!expectResponse) return [];

            byte[] resp = _profile.Transport switch
            {
                ModbusTransportType.TcpTls => ReadMbap(_stream),
                ModbusTransportType.AsciiOverTcp => ReadAsciiLine(_stream),
                _ => ReadRtuStream(_stream)
            };
            sw.Stop();
            EmitTraffic(false, resp, _profile.Transport.ToString(), sw.Elapsed);
            return resp;
        }
        catch (Exception ex) when (ex is not ModbusProtocolException and not ModbusInvalidResponseException)
        {
            sw.Stop();
            EmitTraffic(false, [], _profile.Transport.ToString(), sw.Elapsed, error: ex.Message);
            Disconnect();
            throw new ModbusNoResponseException($"{_profile.Transport} I/O error: {ex.Message}");
        }
    }

    private byte[] BuildMbap(byte unitId, byte[] pdu)
    {
        ushort tid = ++_tid;
        int len = pdu.Length + 1;
        byte[] adu = new byte[7 + pdu.Length];
        adu[0] = (byte)(tid >> 8);
        adu[1] = (byte)(tid & 0xFF);
        adu[4] = (byte)(len >> 8);
        adu[5] = (byte)(len & 0xFF);
        adu[6] = unitId;
        Buffer.BlockCopy(pdu, 0, adu, 7, pdu.Length);
        return adu;
    }

    private static byte[] ReadExact(Stream stream, int count)
    {
        byte[] buf = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int n = stream.Read(buf, offset, count - offset);
            if (n <= 0) throw new EndOfStreamException("Connection closed by remote peer.");
            offset += n;
        }
        return buf;
    }

    private static byte[] ReadMbap(Stream stream)
    {
        byte[] hdr = ReadExact(stream, 6);
        int len = (hdr[4] << 8) | hdr[5];
        if (len < 2 || len > 254) throw new ModbusInvalidResponseException($"Invalid MBAP length {len}.");
        byte[] body = ReadExact(stream, len);
        byte[] full = new byte[6 + len];
        Buffer.BlockCopy(hdr, 0, full, 0, 6);
        Buffer.BlockCopy(body, 0, full, 6, len);
        return full;
    }

    private static byte[] ReadRtuStream(Stream stream)
    {
        byte[] head = ReadExact(stream, 2);
        byte fc = head[1];
        if ((fc & 0x80) != 0)
        {
            byte[] tail = ReadExact(stream, 3);
            return [head[0], head[1], tail[0], tail[1], tail[2]];
        }
        if (fc is 1 or 2 or 3 or 4 or 17 or 23)
        {
            byte[] lenBuf = ReadExact(stream, 1);
            int byteCount = lenBuf[0];
            byte[] dataAndCrc = ReadExact(stream, byteCount + 2);
            byte[] full = new byte[3 + dataAndCrc.Length];
            full[0] = head[0];
            full[1] = head[1];
            full[2] = lenBuf[0];
            Buffer.BlockCopy(dataAndCrc, 0, full, 3, dataAndCrc.Length);
            return full;
        }
        if (fc is 5 or 6 or 8 or 11 or 15 or 16)
        {
            byte[] tail = ReadExact(stream, 6);
            return [head[0], head[1], .. tail];
        }
        if (fc == 22)
        {
            byte[] tail = ReadExact(stream, 8);
            return [head[0], head[1], .. tail];
        }
        if (fc == 43)
        {
            // MEI 14 returns a fixed header followed by length-prefixed objects and CRC.
            byte[] header = ReadExact(stream, 6);
            if (header[0] != 14) throw new ModbusInvalidResponseException("Expected MEI 14");
            var frame = new List<byte>(256) { head[0], head[1] };
            frame.AddRange(header);
            for (int i = 0; i < header[5]; i++)
            {
                byte[] descriptor = ReadExact(stream, 2);
                if (frame.Count + 4 + descriptor[1] > 256) throw new ModbusInvalidResponseException("Device identification response too long");
                frame.AddRange(descriptor);
                frame.AddRange(ReadExact(stream, descriptor[1]));
            }
            frame.AddRange(ReadExact(stream, 2));
            return frame.ToArray();
        }
        // Fallback: read available bytes
        byte[] buf = new byte[256];
        int n = stream.Read(buf, 0, buf.Length);
        return [head[0], head[1], .. buf[..n]];
    }

    private static byte[] ReadAsciiLine(Stream stream)
    {
        using var ms = new MemoryStream();
        while (true)
        {
            int b = stream.ReadByte();
            if (b < 0) throw new EndOfStreamException("Connection closed.");
            ms.WriteByte((byte)b);
            if (b == '\n') break;
            if (ms.Length > 600) throw new ModbusInvalidResponseException("ASCII frame too long.");
        }
        return ms.ToArray();
    }

    private static byte[] UnwrapMbap(byte[] req, byte unitId, byte[] resp)
    {
        if (resp.Length < 8) throw new ModbusInvalidResponseException("MBAP response too short.");
        if (resp[0] != req[0] || resp[1] != req[1]) throw new ModbusInvalidResponseException("Transaction ID mismatch.");
        if (resp[6] != unitId) throw new ModbusInvalidResponseException("Unit ID mismatch.");
        return resp[7..];
    }

    private static byte[] UnwrapRtu(byte unitId, byte[] resp)
    {
        if (!ModbusCrcAndLrc.VerifyCrc16(resp)) throw new ModbusInvalidResponseException("RTU CRC mismatch.");
        if (resp[0] != unitId) throw new ModbusInvalidResponseException("Unit ID mismatch.");
        return resp[1..^2];
    }

    private static byte[] UnwrapAscii(byte unitId, byte[] resp)
    {
        byte[] payload = ModbusCrcAndLrc.ParseAsciiFrame(Encoding.ASCII.GetString(resp));
        if (payload.Length < 2 || payload[0] != unitId) throw new ModbusInvalidResponseException("ASCII Unit ID mismatch.");
        return payload[1..];
    }
}

public static class ModbusTransportFactory
{
    public static IModbusTransportSession Create(ConnectionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var opts = profile.ToDriverOptions();
        return profile.Transport switch
        {
            ModbusTransportType.Tcp => new UnifiedMasterTransportSession(new ModbusTCPMaster(profile.Host, profile.Port, opts), "TCP"),
            ModbusTransportType.SerialRtu => new UnifiedMasterTransportSession(
                new ModbusRTUMaster(new SerialPort(profile.PortName, profile.BaudRate, profile.Parity, profile.DataBits, profile.StopBits), opts), "RTU"),
            ModbusTransportType.SerialAscii => new UnifiedMasterTransportSession(
                new ModbusASCIIMaster(new SerialPort(profile.PortName, profile.BaudRate, profile.Parity, profile.DataBits, profile.StopBits), opts), "ASCII"),
            ModbusTransportType.Udp or ModbusTransportType.RtuOverUdp or ModbusTransportType.AsciiOverUdp
                => new ModbusUdpTransportSession(profile),
            ModbusTransportType.RtuOverTcp or ModbusTransportType.AsciiOverTcp or ModbusTransportType.TcpTls
                => new ModbusStreamTransportSession(profile),
            _ => throw new NotSupportedException($"Unsupported transport {profile.Transport}.")
        };
    }
}
