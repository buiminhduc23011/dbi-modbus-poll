using System.IO.Ports;
using System.Text.Json.Serialization;
using DBI.Drivers.Modbus.Comm;

namespace DBI.ModbusPoll.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ModbusTransportType
{
    Tcp,
    SerialRtu,
    SerialAscii,
    Udp,
    RtuOverTcp,
    AsciiOverTcp,
    RtuOverUdp,
    AsciiOverUdp,
    TcpTls
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
    Error
}

public sealed class ConnectionProfile
{
    public string Id { get; set; } = $"conn-{Guid.NewGuid().ToString("N")[..6]}";
    public string Name { get; set; } = "Default Connection";
    public ModbusTransportType Transport { get; set; } = ModbusTransportType.Tcp;

    // Network
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 502;
    public bool KeepAlive { get; set; } = true;

    // TLS (Modbus/TCP Security)
    public string? TlsTargetHost { get; set; }
    public string? ClientCertificatePath { get; set; }
    [JsonIgnore]
    public string? ClientCertificatePassword { get; set; }
    public bool AllowInsecureTls { get; set; }

    // Serial
    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 19200;
    public int DataBits { get; set; } = 8;
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Parity Parity { get; set; } = Parity.Even;
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public StopBits StopBits { get; set; } = StopBits.One;
    public bool RtsToggle { get; set; }
    public int RtsPreDelayMs { get; set; }
    public int RtsPostDelayMs { get; set; }
    public bool DtrEnable { get; set; }
    public bool RemoveEcho { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Handshake Handshake { get; set; } = Handshake.None;

    // Timing & Retry
    public int ConnectTimeoutMs { get; set; } = 3000;
    public int ResponseTimeoutMs { get; set; } = 1000;
    public int InterFrameDelayMs { get; set; } = 20;
    public int Retries { get; set; } = 0;
    public bool AutoReconnect { get; set; } = true;

    public ModbusConnectionOptions ToDriverOptions() => new()
    {
        ConnectTimeoutMs = Math.Max(100, ConnectTimeoutMs),
        ResponseTimeoutMs = Math.Max(50, ResponseTimeoutMs),
        InterFrameDelayMs = Math.Max(0, InterFrameDelayMs),
        RtsEnable = RtsToggle,
        ToggleRtsOnWrite = RtsToggle,
        KeepAlive = KeepAlive,
        RemoveEcho = RemoveEcho,
        RtsPreDelayMs = RtsPreDelayMs,
        RtsPostDelayMs = RtsPostDelayMs,
        DtrEnable = DtrEnable,
        Handshake = Handshake
    };

    public string Summary => Transport switch
    {
        ModbusTransportType.SerialRtu => $"RTU {PortName} {BaudRate}-{DataBits}{Parity.ToString()[0]}{(StopBits == StopBits.Two ? 2 : 1)}",
        ModbusTransportType.SerialAscii => $"ASCII {PortName} {BaudRate}-{DataBits}{Parity.ToString()[0]}{(StopBits == StopBits.Two ? 2 : 1)}",
        _ => $"{Transport} {Host}:{Port}"
    };

    public ConnectionProfile Clone() => (ConnectionProfile)MemberwiseClone();
}

public sealed record ModbusTrafficRecord(
    DateTimeOffset Timestamp,
    bool IsTransmit,
    byte[] Frame,
    string Transport,
    TimeSpan Elapsed,
    string? Decoded = null,
    string? Error = null)
{
    public string Hex => BitConverter.ToString(Frame).Replace('-', ' ');
}
