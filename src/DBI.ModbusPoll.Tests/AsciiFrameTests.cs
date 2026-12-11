using DBI.Drivers.Modbus.ASCII;
using DBI.Drivers.Modbus.Exceptions;

namespace DBI.ModbusPoll.Tests;

public class AsciiFrameTests
{
    [Fact]
    public void ValidatesLrcAndExceptionFunction()
    {
        const string request = ":010300000001FB\r";
        Assert.Equal(new byte[] { 1, 3, 2, 0, 42, 0xd0 }, ModbusASCIIMaster.DecodeResponse(request, ":010302002AD0\r"));
        Assert.Throws<ModbusInvalidResponseException>(() => ModbusASCIIMaster.DecodeResponse(request, ":010302002AD1\r"));
        var error = Assert.Throws<ModbusProtocolException>(() => ModbusASCIIMaster.DecodeResponse(request, ":0183027A\r"));
        Assert.Equal(2, error.ExceptionCode);
    }
}
