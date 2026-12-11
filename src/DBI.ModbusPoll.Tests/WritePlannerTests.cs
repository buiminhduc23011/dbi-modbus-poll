using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class WritePlannerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FiveSelectedCellsUseOneTransaction(bool bits)
    {
        await using var slave = new ModbusSlaveServer();
        slave.Start(0, ModbusTransportType.Tcp, System.Net.IPAddress.Loopback);
        await using var session = new ModbusSession(new ConnectionProfile { Port = slave.ListeningPort });
        await session.ConnectAsync();
        var block = new PollBlock { StartAddress = 10, Function = bits ? ModbusFunction.ReadCoils : ModbusFunction.ReadHoldingRegisters };
        block.GetOrCreateCell(2).Format = DisplayFormat.Hex;
        var plan = WritePlanner.Build(block, [2, 3, 4, 5, 6],
            bits ? ["1", "0", "ON", "0 (OFF)", "true"] : ["0xFF", "2", "-1", "4", "5"], new());
        Assert.Equal(12, plan.Address);
        if (bits)
        {
            Assert.Equal(ModbusFunction.WriteMultipleCoils, plan.Function);
            await session.WriteMultipleCoilsAsync(1, plan.Address, plan.Coils);
            Assert.Equal(new[] { true, false, true, false, true }, slave.Store.Coils[12..17]);
        }
        else
        {
            Assert.Equal(ModbusFunction.WriteMultipleRegisters, plan.Function);
            await session.WriteMultipleRegistersAsync(1, plan.Address, plan.Registers);
            Assert.Equal(new ushort[] { 255, 2, 65535, 4, 5 }, slave.Store.HoldingRegisters[12..17]);
        }
        Assert.Equal(1, session.Diagnostics.TxCount);
        Assert.Throws<ArgumentException>(() => WritePlanner.Build(block, [2, 4], ["1", "1"], new()));
    }
}
