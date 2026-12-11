using System.Net;
using DBI.Drivers.Modbus.Exceptions;
using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class EndToEndSlaveTests
{
    [Fact]
    public async Task TcpSlave_AllStandardAndExtendedFunctions_Work()
    {
        await using var slave = new ModbusSlaveServer();
        slave.Start(0, ModbusTransportType.Tcp, IPAddress.Loopback);
        slave.Store.SetHoldingRegister(0, 1234);
        slave.Store.SetHoldingRegister(1, 5678);
        slave.Store.SetInputRegister(0, 42);
        slave.Store.SetCoil(0, true);
        slave.Store.SetDiscreteInput(1, true);

        var profile = new ConnectionProfile { Transport = ModbusTransportType.Tcp, Host = "127.0.0.1", Port = slave.ListeningPort };
        await using var session = new ModbusSession(profile);
        await session.ConnectAsync();

        // Standard reads
        Assert.Equal(new ushort[] { 1234, 5678 }, await session.ReadHoldingRegistersAsync(1, 0, 2));
        Assert.Equal(new ushort[] { 42 }, await session.ReadInputRegistersAsync(1, 0, 1));
        Assert.Equal(new[] { true, false }, await session.ReadCoilsAsync(1, 0, 2));
        Assert.Equal(new[] { false, true }, await session.ReadDiscreteInputsAsync(1, 0, 2));

        // Standard writes
        await session.WriteSingleRegisterAsync(1, 5, 999);
        Assert.Equal((ushort)999, slave.Store.HoldingRegisters[5]);

        await session.WriteMultipleRegistersAsync(1, 10, [11, 22, 33]);
        Assert.Equal(new ushort[] { 11, 22, 33 }, await session.ReadHoldingRegistersAsync(1, 10, 3));

        await session.WriteSingleCoilAsync(1, 3, true);
        Assert.True(slave.Store.Coils[3]);

        await session.WriteMultipleCoilsAsync(1, 4, [true, false, true]);
        Assert.Equal(new[] { true, false, true }, await session.ReadCoilsAsync(1, 4, 3));

        // Extended FCs: FC08, FC11, FC17, FC22, FC23, FC43/14
        Assert.Equal((ushort)0x1234, await session.DiagnosticsAsync(1, 0x0000, 0x1234));
        var ev = await session.GetCommEventCounterAsync(1);
        Assert.True(ev.EventCount > 0);

        var srv = await session.ReportServerIdAsync(1);
        Assert.True(srv.RunIndicatorOn);
        Assert.Contains("DBI", srv.Text);

        slave.Store.SetHoldingRegister(20, 0x00F0);
        await session.MaskWriteRegisterAsync(1, 20, 0x00FF, 0x0005);
        Assert.Equal((ushort)0x00F0, slave.Store.HoldingRegisters[20]); // (0x00F0 & 0x00FF) | (0x0005 & ~0x00FF) = 0x00F0
        await session.MaskWriteRegisterAsync(1, 20, 0x00F0, 0x0005);
        Assert.Equal((ushort)0x00F5, slave.Store.HoldingRegisters[20]);

        ushort[] rw = await session.ReadWriteMultipleRegistersAsync(1, 30, 2, 30, [77, 88]);
        Assert.Equal(new ushort[] { 77, 88 }, rw);

        var devId = await session.ReadDeviceIdentificationAsync(1, 1, 0);
        Assert.Equal("DBI", devId.Objects[0]);
        Assert.Equal("DBI-MODBUS-SLAVE", devId.Objects[1]);

        // Exception injection
        slave.Store.ForcedExceptionCode = 0x02;
        var pex = await Assert.ThrowsAsync<ModbusProtocolException>(() => session.ReadHoldingRegistersAsync(1, 0, 1));
        Assert.Equal((byte)0x02, pex.ExceptionCode);
    }

    [Fact]
    public async Task Udp_And_RtuOverTcp_Transports_WorkEndToEnd()
    {
        // UDP
        await using (var udpSlave = new ModbusSlaveServer())
        {
            udpSlave.Start(0, ModbusTransportType.Udp, IPAddress.Loopback);
            udpSlave.Store.SetHoldingRegister(0, 321);
            await using var udpSession = new ModbusSession(new ConnectionProfile
            {
                Transport = ModbusTransportType.Udp,
                Host = "127.0.0.1",
                Port = udpSlave.ListeningPort
            });
            await udpSession.ConnectAsync();
            Assert.Equal(new ushort[] { 321 }, await udpSession.ReadHoldingRegistersAsync(1, 0, 1));
        }

        // RTU over TCP
        await using (var rtuTcpSlave = new ModbusSlaveServer())
        {
            rtuTcpSlave.Start(0, ModbusTransportType.RtuOverTcp, IPAddress.Loopback);
            rtuTcpSlave.Store.SetHoldingRegister(2, 654);
            await using var rtuTcpSession = new ModbusSession(new ConnectionProfile
            {
                Transport = ModbusTransportType.RtuOverTcp,
                Host = "127.0.0.1",
                Port = rtuTcpSlave.ListeningPort
            });
            await rtuTcpSession.ConnectAsync();
            Assert.Equal(new ushort[] { 654 }, await rtuTcpSession.ReadHoldingRegistersAsync(1, 2, 1));
        }
    }

    [Fact]
    public async Task PollScheduler_ScanService_And_WriteSafety_Work()
    {
        await using var slave = new ModbusSlaveServer();
        slave.Start(0, ModbusTransportType.Tcp, IPAddress.Loopback);
        slave.AllowedUnitIds.Add(1);
        slave.Store.SetHoldingRegister(0, 100);
        slave.Store.SetHoldingRegister(1, 200);

        await using var session = new ModbusSession(new ConnectionProfile { Transport = ModbusTransportType.Tcp, Host = "127.0.0.1", Port = slave.ListeningPort, ResponseTimeoutMs = 200 });
        await session.ConnectAsync();

        // Scheduler PollOnce
        await using var scheduler = new PollScheduler();
        var block = new PollBlock { Name = "B1", SlaveId = 1, StartAddress = 0, Quantity = 2, ScanRateMs = 0 };
        scheduler.RegisterOrUpdate(block, () => session);
        var snap = await scheduler.PollOnceAsync(block.Id);
        Assert.NotNull(snap);
        Assert.Equal(DataQuality.Good, snap!.Quality);
        Assert.Equal(new ushort[] { 100, 200 }, snap.Registers);

        // Address scan
        var addrScan = await ScanService.ScanAddressesAsync(session, 1, ModbusFunction.ReadHoldingRegisters, 0, 1);
        Assert.Equal(2, addrScan.Count);
        Assert.All(addrScan, r => Assert.True(r.Success));

        // Write safety
        var safety = new WriteSafetyService();
        safety.Policy.RequireWriteEnable = true;
        safety.Policy.WriteEnabled = false;
        Assert.Throws<InvalidOperationException>(() => safety.ValidateBeforeWrite(null, 10));

        safety.Policy.WriteEnabled = true;
        safety.Policy.EnforceMinMax = true;
        safety.Policy.VerifyReadBack = true;
        var cell = new CellConfig { Min = 0, Max = 500 };
        Assert.Throws<ArgumentOutOfRangeException>(() => safety.ValidateBeforeWrite(cell, 999));

        await session.WriteSingleRegisterAsync(1, 0, 250);
        Assert.True(await safety.VerifyReadBackRegistersAsync(session, 1, 0, [250]));
    }
}
