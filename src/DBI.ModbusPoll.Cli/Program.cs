using System.IO.Ports;
using System.Text.Json;
using DBI.ModbusPoll.Core;

try
{
    bool jsonOutput = args.Contains("--json", StringComparer.OrdinalIgnoreCase);
    string[] positional = args.Where(a => !a.Equals("--json", StringComparison.OrdinalIgnoreCase)).ToArray();

    if (positional.Length < 4)
        throw new ArgumentException(
            "Usage:\n" +
            "  tcp|udp|rtu-tcp|rtu|ascii read|read-ir|read-coils|read-di <host|portName> <port|baud> <unit> <address> <count> [--json]\n" +
            "  tcp|udp|rtu-tcp|rtu|ascii write|write-coil <host|portName> <port|baud> <unit> <address> <value> [--json]\n" +
            "  tcp|udp|rtu-tcp|rtu|ascii device-id <host|portName> <port|baud> <unit> [--json]\n" +
            "  tcp|udp|rtu-tcp|rtu|ascii scan-slave <host|portName> <port|baud> <startId> <endId> [--json]");

    string transportArg = positional[0].ToLowerInvariant();
    string cmd = positional[1].ToLowerInvariant();

    var profile = new ConnectionProfile
    {
        Transport = transportArg switch
        {
            "tcp" => ModbusTransportType.Tcp,
            "udp" => ModbusTransportType.Udp,
            "rtu-tcp" => ModbusTransportType.RtuOverTcp,
            "rtu" => ModbusTransportType.SerialRtu,
            "ascii" => ModbusTransportType.SerialAscii,
            _ => throw new ArgumentException($"Unsupported transport '{transportArg}'.")
        },
        Host = positional[2],
        PortName = positional[2],
        Port = int.Parse(positional[3]),
        BaudRate = int.Parse(positional[3]),
        DataBits = transportArg == "ascii" ? 7 : 8,
        Parity = transportArg == "ascii" ? Parity.Even : Parity.None
    };

    await using var session = new ModbusSession(profile);
    await session.ConnectAsync();

    object result;
    switch (cmd)
    {
        case "read":
            result = await session.ReadHoldingRegistersAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), ushort.Parse(positional[6]), true);
            break;
        case "read-ir":
            result = await session.ReadInputRegistersAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), ushort.Parse(positional[6]), true);
            break;
        case "read-coils":
            result = await session.ReadCoilsAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), ushort.Parse(positional[6]), true);
            break;
        case "read-di":
            result = await session.ReadDiscreteInputsAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), ushort.Parse(positional[6]), true);
            break;
        case "write":
            await session.WriteSingleRegisterAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), ushort.Parse(positional[6]));
            result = new { status = "OK" };
            break;
        case "write-coil":
            bool bVal = positional[6] is "1" or "true" or "TRUE";
            await session.WriteSingleCoilAsync(byte.Parse(positional[4]), uint.Parse(positional[5]), bVal);
            result = new { status = "OK" };
            break;
        case "device-id":
            result = await session.ReadDeviceIdentificationAsync(byte.Parse(positional[4]));
            break;
        case "scan-slave":
            result = await ScanService.ScanSlavesAsync(session, byte.Parse(positional[4]), byte.Parse(positional[5]));
            break;
        default:
            throw new ArgumentException($"Unknown command '{cmd}'.");
    }

    if (jsonOutput)
    {
        Console.WriteLine(JsonSerializer.Serialize(result, WorkspaceService.JsonOptions));
    }
    else if (result is ushort[] regs)
    {
        Console.WriteLine(string.Join(" ", regs));
    }
    else if (result is bool[] bits)
    {
        Console.WriteLine(string.Join(" ", bits.Select(b => b ? "1" : "0")));
    }
    else
    {
        Console.WriteLine(JsonSerializer.Serialize(result));
    }

    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
