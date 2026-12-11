using DBI.Drivers.Modbus.RTU;
using DBI.Drivers.Modbus.Exceptions;

namespace DBI.ModbusPoll.Tests;

public class RtuFrameTests
{
    private static byte[] Frame(params byte[] content)
    {
        byte[] frame = new byte[content.Length + 2];
        content.CopyTo(frame, 0);
        ushort crc = ModbusRTUMessage.ComputeCrc(frame, content.Length);
        frame[^2] = (byte)crc; frame[^1] = (byte)(crc >> 8);
        return frame;
    }

    [Fact]
    public void ChecksUnitFunctionLengthAndException()
    {
        var request = Frame(1, 3, 0, 0, 0, 1);
        ModbusRTUMaster.ValidateResponse(request, Frame(1, 3, 2, 0, 42));
        Assert.Throws<ModbusInvalidResponseException>(() => ModbusRTUMaster.ValidateResponse(request, Frame(2, 3, 2, 0, 42)));
        Assert.Throws<ModbusInvalidResponseException>(() => ModbusRTUMaster.ValidateResponse(request, Frame(1, 4, 2, 0, 42)));
        Assert.Throws<ModbusInvalidResponseException>(() => ModbusRTUMaster.ValidateResponse(request, Frame(1, 3, 1, 42)));
        Assert.Equal(2, Assert.Throws<ModbusProtocolException>(() => ModbusRTUMaster.ValidateResponse(request, Frame(1, 0x83, 2))).ExceptionCode);
    }
}
