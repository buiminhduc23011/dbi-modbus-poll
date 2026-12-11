using DBI.Drivers.Modbus.Comm;
using DBI.Drivers.Modbus.TCP;
using DBI.Drivers.Modbus.RTU;
using DBI.Drivers.Modbus.ASCII;
using DBI.ModbusPoll.Core;
using System.IO.Ports;

try
{
    if (args.Length != 7 || (args[0] != "tcp" && args[0] != "rtu" && args[0] != "ascii") || (args[1] != "read" && args[1] != "write"))
        throw new ArgumentException("Usage: tcp|rtu|ascii read|write host-or-port tcp-port-or-baud unit address count-or-value");
    IUnifiedModbusMaster master = args[0] switch
    {
        "tcp" => new ModbusTCPMaster(args[2], int.Parse(args[3])),
        "rtu" => new ModbusRTUMaster(args[2], int.Parse(args[3])),
        _ => new ModbusASCIIMaster(args[2], int.Parse(args[3]), 7, StopBits.One, Parity.Even)
    };
    await using var session = new ModbusSession(master);
    await session.ConnectAsync();
    byte unit = byte.Parse(args[4]);
    uint address = uint.Parse(args[5]);
    ushort countOrValue = ushort.Parse(args[6]);
    if (args[1] == "read")
        Console.WriteLine(string.Join(" ", await session.ReadHoldingRegistersAsync(unit, address, countOrValue, true)));
    else
    {
        await session.WriteSingleRegisterAsync(unit, address, countOrValue);
        Console.WriteLine("OK");
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
