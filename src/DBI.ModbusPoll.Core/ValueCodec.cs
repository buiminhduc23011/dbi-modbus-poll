using System.Buffers.Binary;

namespace DBI.ModbusPoll.Core;

public enum WordOrder { ABCD, BADC, CDAB, DCBA }

public static class ValueCodec
{
    public static ushort DecodeUInt16(ushort word, bool swapBytes = false) => swapBytes ? BinaryPrimitives.ReverseEndianness(word) : word;
    public static short DecodeInt16(ushort word, bool swapBytes = false) => unchecked((short)DecodeUInt16(word, swapBytes));
    public static int DecodeInt32(ReadOnlySpan<ushort> words, WordOrder order) => unchecked((int)DecodeUInt32(words, order));
    public static long DecodeInt64(ReadOnlySpan<ushort> words, WordOrder order) => unchecked((long)DecodeUInt64(words, order));
    public static float DecodeFloat32(ReadOnlySpan<ushort> words, WordOrder order) => BitConverter.Int32BitsToSingle(DecodeInt32(words, order));
    public static double DecodeFloat64(ReadOnlySpan<ushort> words, WordOrder order) => BitConverter.Int64BitsToDouble(DecodeInt64(words, order));
    public static double Scale(double value, double x1, double y1, double x2, double y2)
        => x1 == x2 ? throw new ArgumentException("Scaling input points must differ.") : y1 + (value - x1) * (y2 - y1) / (x2 - x1);

    public static ulong DecodeUInt64(ReadOnlySpan<ushort> words, WordOrder order)
    {
        if (words.Length != 4) throw new ArgumentException("Four registers are required.", nameof(words));
        ValidateOrder(order);
        ulong result = 0;
        for (int i = 0; i < 4; i++)
        {
            var word = words[order is WordOrder.CDAB or WordOrder.DCBA ? 3 - i : i];
            if (order is WordOrder.BADC or WordOrder.DCBA) word = BinaryPrimitives.ReverseEndianness(word);
            result = (result << 16) | word;
        }
        return result;
    }

    public static ushort[] EncodeUInt64(ulong value, WordOrder order)
    {
        ValidateOrder(order);
        ushort[] result = new ushort[4];
        for (int i = 0; i < 4; i++)
        {
            ushort word = (ushort)(value >> (48 - 16 * i));
            if (order is WordOrder.BADC or WordOrder.DCBA) word = BinaryPrimitives.ReverseEndianness(word);
            result[order is WordOrder.CDAB or WordOrder.DCBA ? 3 - i : i] = word;
        }
        return result;
    }

    public static ushort[] EncodeUInt32(uint value, WordOrder order)
    {
        ValidateOrder(order);
        ushort[] words = [(ushort)(value >> 16), (ushort)value];
        if (order is WordOrder.BADC or WordOrder.DCBA)
            for (int i = 0; i < words.Length; i++) words[i] = BinaryPrimitives.ReverseEndianness(words[i]);
        if (order is WordOrder.CDAB or WordOrder.DCBA) Array.Reverse(words);
        return words;
    }

    private static void ValidateOrder(WordOrder order)
    {
        if (!Enum.IsDefined(order)) throw new ArgumentOutOfRangeException(nameof(order));
    }

    public static uint DecodeUInt32(ReadOnlySpan<ushort> words, WordOrder order)
    {
        if (words.Length != 2) throw new ArgumentException("Two registers are required.", nameof(words));
        ValidateOrder(order);
        Span<byte> bytes = stackalloc byte[4];
        for (int i = 0; i < 2; i++) BinaryPrimitives.WriteUInt16BigEndian(bytes[(2 * i)..], words[i]);
        if (order is WordOrder.BADC or WordOrder.DCBA) { (bytes[0], bytes[1]) = (bytes[1], bytes[0]); (bytes[2], bytes[3]) = (bytes[3], bytes[2]); }
        if (order is WordOrder.CDAB or WordOrder.DCBA) { (bytes[0], bytes[2]) = (bytes[2], bytes[0]); (bytes[1], bytes[3]) = (bytes[3], bytes[1]); }
        return BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }
}
