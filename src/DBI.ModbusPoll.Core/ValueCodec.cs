using System.Buffers.Binary;
using System.Globalization;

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

    public static double Unscale(double scaledValue, double x1, double y1, double x2, double y2)
        => y1 == y2 ? throw new ArgumentException("Scaling output points must differ.") : x1 + (scaledValue - y1) * (x2 - x1) / (y2 - y1);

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

    public static ushort[] EncodeInt32(int value, WordOrder order) => EncodeUInt32(unchecked((uint)value), order);
    public static ushort[] EncodeInt64(long value, WordOrder order) => EncodeUInt64(unchecked((ulong)value), order);
    public static ushort[] EncodeFloat32(float value, WordOrder order) => EncodeInt32(BitConverter.SingleToInt32Bits(value), order);
    public static ushort[] EncodeFloat64(double value, WordOrder order) => EncodeInt64(BitConverter.DoubleToInt64Bits(value), order);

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

    public static (string Text, double NumericValue) FormatRegister(
        ReadOnlySpan<ushort> registers,
        int index,
        DisplayFormat format,
        ScalingConfig? scaling = null,
        ValueNamesConfig? valueNames = null)
    {
        int width = format.RegisterWidth();
        if (index < 0 || index + width > registers.Length)
            return ("--", double.NaN);

        var slice = registers.Slice(index, width);
        double numeric;
        string formatted;
        long? integerKey = null;

        switch (format)
        {
            case DisplayFormat.Signed:
                short s16 = DecodeInt16(slice[0]);
                numeric = s16;
                integerKey = s16;
                formatted = s16.ToString(CultureInfo.InvariantCulture);
                break;
            case DisplayFormat.Unsigned:
                ushort u16 = slice[0];
                numeric = u16;
                integerKey = u16;
                formatted = u16.ToString(CultureInfo.InvariantCulture);
                break;
            case DisplayFormat.Hex:
                numeric = slice[0];
                integerKey = slice[0];
                formatted = $"0x{slice[0]:X4}";
                break;
            case DisplayFormat.Binary:
                numeric = slice[0];
                integerKey = slice[0];
                formatted = Convert.ToString(slice[0], 2).PadLeft(16, '0');
                break;
            case DisplayFormat.AsciiHex:
                byte hi = (byte)(slice[0] >> 8);
                byte lo = (byte)(slice[0] & 0xFF);
                char c1 = hi is >= 32 and <= 126 ? (char)hi : '.';
                char c2 = lo is >= 32 and <= 126 ? (char)lo : '.';
                numeric = slice[0];
                formatted = $"{c1}{c2} ({hi:X2} {lo:X2})";
                break;
            case DisplayFormat.LongABCD:
            case DisplayFormat.LongCDAB:
            case DisplayFormat.LongBADC:
            case DisplayFormat.LongDCBA:
                int i32 = DecodeInt32(slice, ExtractOrder(format));
                numeric = i32;
                integerKey = i32;
                formatted = i32.ToString(CultureInfo.InvariantCulture);
                break;
            case DisplayFormat.ULongABCD:
            case DisplayFormat.ULongCDAB:
            case DisplayFormat.ULongBADC:
            case DisplayFormat.ULongDCBA:
                uint u32 = DecodeUInt32(slice, ExtractOrder(format));
                numeric = u32;
                integerKey = u32;
                formatted = u32.ToString(CultureInfo.InvariantCulture);
                break;
            case DisplayFormat.FloatABCD:
            case DisplayFormat.FloatCDAB:
            case DisplayFormat.FloatBADC:
            case DisplayFormat.FloatDCBA:
                float f32 = DecodeFloat32(slice, ExtractOrder(format));
                numeric = f32;
                formatted = FormatFloat(f32);
                break;
            case DisplayFormat.DoubleABCD:
            case DisplayFormat.DoubleCDAB:
            case DisplayFormat.DoubleBADC:
            case DisplayFormat.DoubleDCBA:
                double f64 = DecodeFloat64(slice, ExtractOrder(format));
                numeric = f64;
                formatted = FormatDouble(f64);
                break;
            case DisplayFormat.Int64ABCD:
            case DisplayFormat.Int64CDAB:
            case DisplayFormat.Int64BADC:
            case DisplayFormat.Int64DCBA:
                long i64 = DecodeInt64(slice, ExtractOrder(format));
                numeric = i64;
                integerKey = i64;
                formatted = i64.ToString(CultureInfo.InvariantCulture);
                break;
            case DisplayFormat.UInt64ABCD:
            case DisplayFormat.UInt64CDAB:
            case DisplayFormat.UInt64BADC:
            case DisplayFormat.UInt64DCBA:
                ulong u64 = DecodeUInt64(slice, ExtractOrder(format));
                numeric = u64;
                formatted = u64.ToString(CultureInfo.InvariantCulture);
                break;
            default:
                numeric = slice[0];
                formatted = slice[0].ToString(CultureInfo.InvariantCulture);
                break;
        }

        if (valueNames is { Enabled: true } && integerKey.HasValue && valueNames.Map.TryGetValue(integerKey.Value, out string? mapped))
        {
            return ($"{mapped} ({integerKey.Value})", numeric);
        }

        if (scaling is { Enabled: true } && format.SupportsScaling() && scaling.RawMin != scaling.RawMax)
        {
            double scaled = Scale(numeric, scaling.RawMin, scaling.ScaledMin, scaling.RawMax, scaling.ScaledMax);
            int prec = Math.Clamp(scaling.Precision, 0, 8);
            string numText = scaled.ToString($"F{prec}", CultureInfo.InvariantCulture);
            formatted = string.IsNullOrWhiteSpace(scaling.Unit) ? numText : $"{numText} {scaling.Unit}";
            return (formatted, scaled);
        }

        return (formatted, numeric);
    }

    public static ushort[] ParseAndEncode(string input, DisplayFormat format, ScalingConfig? scaling = null)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new FormatException("Value cannot be empty.");

        string text = input.Trim();
        if (scaling is { Enabled: true } && format.SupportsScaling() && scaling.RawMin != scaling.RawMax && scaling.ScaledMin != scaling.ScaledMax)
        {
            double scaled = double.Parse(text, CultureInfo.InvariantCulture);
            double raw = Math.Round(Unscale(scaled, scaling.RawMin, scaling.ScaledMin, scaling.RawMax, scaling.ScaledMax));
            text = ((long)raw).ToString(CultureInfo.InvariantCulture);
        }

        return format switch
        {
            DisplayFormat.Signed => [unchecked((ushort)short.Parse(text, CultureInfo.InvariantCulture))],
            DisplayFormat.Unsigned => [ushort.Parse(text, CultureInfo.InvariantCulture)],
            DisplayFormat.Hex => [Convert.ToUInt16(text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text, 16)],
            DisplayFormat.Binary => [Convert.ToUInt16(text.Replace(" ", ""), 2)],
            DisplayFormat.AsciiHex => EncodeAsciiWord(text),
            DisplayFormat.LongABCD or DisplayFormat.LongCDAB or DisplayFormat.LongBADC or DisplayFormat.LongDCBA
                => EncodeInt32(int.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            DisplayFormat.ULongABCD or DisplayFormat.ULongCDAB or DisplayFormat.ULongBADC or DisplayFormat.ULongDCBA
                => EncodeUInt32(uint.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            DisplayFormat.FloatABCD or DisplayFormat.FloatCDAB or DisplayFormat.FloatBADC or DisplayFormat.FloatDCBA
                => EncodeFloat32(float.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            DisplayFormat.DoubleABCD or DisplayFormat.DoubleCDAB or DisplayFormat.DoubleBADC or DisplayFormat.DoubleDCBA
                => EncodeFloat64(double.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            DisplayFormat.Int64ABCD or DisplayFormat.Int64CDAB or DisplayFormat.Int64BADC or DisplayFormat.Int64DCBA
                => EncodeInt64(long.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            DisplayFormat.UInt64ABCD or DisplayFormat.UInt64CDAB or DisplayFormat.UInt64BADC or DisplayFormat.UInt64DCBA
                => EncodeUInt64(ulong.Parse(text, CultureInfo.InvariantCulture), ExtractOrder(format)),
            _ => [ushort.Parse(text, CultureInfo.InvariantCulture)]
        };
    }

    public static WordOrder ExtractOrder(DisplayFormat format) => format switch
    {
        DisplayFormat.LongCDAB or DisplayFormat.ULongCDAB or DisplayFormat.FloatCDAB or DisplayFormat.DoubleCDAB or DisplayFormat.Int64CDAB or DisplayFormat.UInt64CDAB => WordOrder.CDAB,
        DisplayFormat.LongBADC or DisplayFormat.ULongBADC or DisplayFormat.FloatBADC or DisplayFormat.DoubleBADC or DisplayFormat.Int64BADC or DisplayFormat.UInt64BADC => WordOrder.BADC,
        DisplayFormat.LongDCBA or DisplayFormat.ULongDCBA or DisplayFormat.FloatDCBA or DisplayFormat.DoubleDCBA or DisplayFormat.Int64DCBA or DisplayFormat.UInt64DCBA => WordOrder.DCBA,
        _ => WordOrder.ABCD
    };

    private static ushort[] EncodeAsciiWord(string text)
    {
        byte hi = text.Length > 0 ? (byte)text[0] : (byte)0;
        byte lo = text.Length > 1 ? (byte)text[1] : (byte)0;
        return [(ushort)((hi << 8) | lo)];
    }

    private static string FormatFloat(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsPositiveInfinity(value)) return "+Infinity";
        if (float.IsNegativeInfinity(value)) return "-Infinity";
        return value.ToString("G7", CultureInfo.InvariantCulture);
    }

    private static string FormatDouble(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "+Infinity";
        if (double.IsNegativeInfinity(value)) return "-Infinity";
        return value.ToString("G15", CultureInfo.InvariantCulture);
    }

    private static void ValidateOrder(WordOrder order)
    {
        if (!Enum.IsDefined(order)) throw new ArgumentOutOfRangeException(nameof(order));
    }
}
