using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Tests;

public class ValueCodecTests
{
    [Theory]
    [InlineData(WordOrder.ABCD, 0x1234, 0x5678)]
    [InlineData(WordOrder.BADC, 0x3412, 0x7856)]
    [InlineData(WordOrder.CDAB, 0x5678, 0x1234)]
    [InlineData(WordOrder.DCBA, 0x7856, 0x3412)]
    public void DecodeUInt32HonorsByteAndWordOrder(WordOrder order, ushort first, ushort second)
        => Assert.Equal(0x12345678U, ValueCodec.DecodeUInt32([first, second], order));

    [Theory]
    [InlineData(WordOrder.ABCD, 0x0123, 0x4567, 0x89ab, 0xcdef)]
    [InlineData(WordOrder.BADC, 0x2301, 0x6745, 0xab89, 0xefcd)]
    [InlineData(WordOrder.CDAB, 0xcdef, 0x89ab, 0x4567, 0x0123)]
    [InlineData(WordOrder.DCBA, 0xefcd, 0xab89, 0x6745, 0x2301)]
    public void DecodeUInt64HonorsOrder(WordOrder order, ushort a, ushort b, ushort c, ushort d)
    {
        ushort[] input = [a, b, c, d];
        Assert.Equal(0x0123456789abcdefUL, ValueCodec.DecodeUInt64(input, order));
        Assert.Equal(input, ValueCodec.EncodeUInt64(0x0123456789abcdefUL, order));
    }

    [Fact]
    public void ScalingUsesTwoPoints()
    {
        Assert.Equal(25, ValueCodec.Scale(250, 0, 0, 1000, 100));
        Assert.Throws<ArgumentException>(() => ValueCodec.Scale(1, 0, 0, 0, 100));
    }
}
