using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class DisplayAndAddressTests
{
    [Fact]
    public void All29Formats_RoundTripCorrectly()
    {
        // Golden 32-bit int: 0x075BCD15 = 123456789
        Assert.Equal("123456789", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("123456789", DisplayFormat.LongABCD), 0, DisplayFormat.LongABCD).Text);
        Assert.Equal("123456789", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("123456789", DisplayFormat.LongCDAB), 0, DisplayFormat.LongCDAB).Text);
        Assert.Equal("123456789", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("123456789", DisplayFormat.LongBADC), 0, DisplayFormat.LongBADC).Text);
        Assert.Equal("123456789", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("123456789", DisplayFormat.LongDCBA), 0, DisplayFormat.LongDCBA).Text);

        // 16-bit formats
        Assert.Equal("-42", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("-42", DisplayFormat.Signed), 0, DisplayFormat.Signed).Text);
        Assert.Equal("65500", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("65500", DisplayFormat.Unsigned), 0, DisplayFormat.Unsigned).Text);
        Assert.Equal("0x1A2B", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("0x1A2B", DisplayFormat.Hex), 0, DisplayFormat.Hex).Text);
        Assert.Equal("0000000010100101", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("10100101", DisplayFormat.Binary), 0, DisplayFormat.Binary).Text);
        Assert.StartsWith("AB", ValueCodec.FormatRegister(ValueCodec.ParseAndEncode("AB", DisplayFormat.AsciiHex), 0, DisplayFormat.AsciiHex).Text);

        // Float32 & Float64 all 4 word orders
        foreach (var fmt in new[] { DisplayFormat.FloatABCD, DisplayFormat.FloatCDAB, DisplayFormat.FloatBADC, DisplayFormat.FloatDCBA })
        {
            var encoded = ValueCodec.ParseAndEncode("12.5", fmt);
            var (text, num) = ValueCodec.FormatRegister(encoded, 0, fmt);
            Assert.Equal(12.5, num, 4);
            Assert.Contains("12.5", text);
        }

        foreach (var fmt in new[] { DisplayFormat.DoubleABCD, DisplayFormat.DoubleCDAB, DisplayFormat.DoubleBADC, DisplayFormat.DoubleDCBA })
        {
            var encoded = ValueCodec.ParseAndEncode("12345.6789", fmt);
            var (_, num) = ValueCodec.FormatRegister(encoded, 0, fmt);
            Assert.Equal(12345.6789, num, 6);
        }

        // Int64 & UInt64
        foreach (var fmt in new[] { DisplayFormat.Int64ABCD, DisplayFormat.Int64CDAB, DisplayFormat.Int64BADC, DisplayFormat.Int64DCBA })
        {
            var encoded = ValueCodec.ParseAndEncode("-9876543210123", fmt);
            Assert.Equal("-9876543210123", ValueCodec.FormatRegister(encoded, 0, fmt).Text);
        }

        foreach (var fmt in new[] { DisplayFormat.UInt64ABCD, DisplayFormat.UInt64CDAB, DisplayFormat.UInt64BADC, DisplayFormat.UInt64DCBA })
        {
            var encoded = ValueCodec.ParseAndEncode("18000000000000000000", fmt);
            Assert.Equal("18000000000000000000", ValueCodec.FormatRegister(encoded, 0, fmt).Text);
        }
    }

    [Fact]
    public void Scaling_ValueNames_And_ConditionalColors_Work()
    {
        var scaling = new ScalingConfig { Enabled = true, RawMin = 0, RawMax = 1000, ScaledMin = 0, ScaledMax = 100, Precision = 1, Unit = "°C" };
        var (text, scaled) = ValueCodec.FormatRegister([500], 0, DisplayFormat.Signed, scaling);
        Assert.Equal("50.0 °C", text);
        Assert.Equal(50.0, scaled, 3);

        var names = ValueNamesConfig.ParseText("0=Idle\n1=Running\n2=Fault");
        Assert.Equal(names.Map, ValueNamesConfig.ParseText(names.ToText()).Map);
        Assert.Equal("Running (1)", ValueCodec.FormatRegister([1], 0, DisplayFormat.Unsigned, null, names).Text);

        var colors = new ConditionalColorsConfig
        {
            Enabled = true,
            Rule1 = new ConditionalColorRule { Operator = ColorConditionOperator.GreaterThan, Threshold = 50, BackgroundHex = "#FFE0B2" },
            Rule2 = new ConditionalColorRule { Operator = ColorConditionOperator.BitwiseAnd16, Threshold = 0x0008, BackgroundHex = "#FFCDD2" }
        };
        Assert.Equal("#FFFFFF", colors.Evaluate(20, 0x0001).BackgroundHex);
        Assert.Equal("#FFE0B2", colors.Evaluate(60, 0x0001).BackgroundHex);
        Assert.Equal("#FFCDD2", colors.Evaluate(60, 0x0008).BackgroundHex);
    }

    [Fact]
    public void AddressParsingFormattingAndLimits_MatchModbusPoll()
    {
        Assert.Equal((ushort)10, ModbusAddress.Parse("40011", ModbusFunction.ReadHoldingRegisters, plcBase1: true, sixDigit: false));
        Assert.Equal((ushort)100, ModbusAddress.Parse("400101", ModbusFunction.ReadHoldingRegisters, plcBase1: true, sixDigit: true));
        Assert.Equal("40001", ModbusAddress.Format(ModbusFunction.ReadHoldingRegisters, 0, plcBase1: true, sixDigit: false));
        Assert.Equal("400101", ModbusAddress.Format(ModbusFunction.ReadHoldingRegisters, 100, plcBase1: true, sixDigit: true));
        Assert.Equal("00010", ModbusAddress.Format(ModbusFunction.ReadHoldingRegisters, 10, plcBase1: false, sixDigit: false));

        Assert.True(ModbusAddress.IsEnronInt32Address(ModbusFunction.ReadHoldingRegisters, 5000));
        Assert.True(ModbusAddress.IsEnronFloat32Address(ModbusFunction.ReadHoldingRegisters, 7000));

        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusAddress.ValidateRange(ModbusFunction.ReadHoldingRegisters, 0, 126));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusAddress.ValidateRange(ModbusFunction.ReadCoils, 0, 2001));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusAddress.ValidateRange(ModbusFunction.ReadHoldingRegisters, 65530, 10));
    }

    [Fact]
    public void Crc16_Lrc_And_HexParser_Work()
    {
        byte[] payload = [0x01, 0x03, 0x00, 0x00, 0x00, 0x0A];
        byte[] rtu = ModbusCrcAndLrc.AppendCrc16(payload);
        Assert.True(ModbusCrcAndLrc.VerifyCrc16(rtu));
        Assert.Equal(0xC5, rtu[^2]);
        Assert.Equal(0xCD, rtu[^1]);

        string ascii = ModbusCrcAndLrc.BuildAsciiFrame(payload);
        Assert.StartsWith(":01030000000A", ascii);
        Assert.EndsWith("\r\n", ascii);
        Assert.Equal(payload, ModbusCrcAndLrc.ParseAsciiFrame(ascii));

        byte[] parsed = ModbusCrcAndLrc.ParseHexBytes("01 03 // comment\n00 00 00 0A");
        Assert.Equal(payload, parsed);
    }
}
