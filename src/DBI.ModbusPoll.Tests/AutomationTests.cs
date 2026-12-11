#if WINDOWS
using System.Reflection;
using System.Runtime.InteropServices;
using DBI.ModbusPoll.Automation;
using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class AutomationTests
{
    [Theory]
    [InlineData(typeof(Automation.Application), "Application")]
    [InlineData(typeof(Document), "Document")]
    public void ClassesExposeDispatchInterfaces(Type type, string name)
    {
        Assert.True(type.GetCustomAttribute<ComVisibleAttribute>()!.Value);
        Assert.Equal($"DBIModbusPoll.{name}", type.GetCustomAttribute<ProgIdAttribute>()!.Value);
        var contract = type.GetCustomAttribute<ComDefaultInterfaceAttribute>()!.Value;
        Assert.Equal(ComInterfaceType.InterfaceIsIDispatch, contract.GetCustomAttribute<InterfaceTypeAttribute>()!.Value);
    }

    [Fact]
    public async Task DocumentReadsWrittenRegisters()
    {
        await using var slave = new ModbusSlaveServer();
        slave.Start(0, ModbusTransportType.Tcp, System.Net.IPAddress.Loopback);
        var app = new Automation.Application { ServerPort = slave.ListeningPort };
        app.OpenConnection();
        try
        {
            var doc = app.NewDocument();
            doc.WriteMultipleRegisters(1, 10, [0, 456]);
            doc.ReadHoldingRegisters(1, 10, 2);
            Assert.True(doc.ReadResult);
            Assert.Equal(new uint[] {456}, doc.UInts_32);
            doc.SetName(1, "Pressure");
            Assert.Equal("Pressure", doc.GetName(1));
        }
        finally { app.CloseConnection(); }
    }
}
#endif
