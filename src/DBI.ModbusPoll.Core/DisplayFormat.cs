using System.Text.Json.Serialization;

namespace DBI.ModbusPoll.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DisplayFormat
{
    Signed,
    Unsigned,
    Hex,
    Binary,
    AsciiHex,
    LongABCD,
    LongCDAB,
    LongBADC,
    LongDCBA,
    ULongABCD,
    ULongCDAB,
    ULongBADC,
    ULongDCBA,
    FloatABCD,
    FloatCDAB,
    FloatBADC,
    FloatDCBA,
    DoubleABCD,
    DoubleCDAB,
    DoubleBADC,
    DoubleDCBA,
    Int64ABCD,
    Int64CDAB,
    Int64BADC,
    Int64DCBA,
    UInt64ABCD,
    UInt64CDAB,
    UInt64BADC,
    UInt64DCBA
}

public static class DisplayFormatExtensions
{
    public static int RegisterWidth(this DisplayFormat format) => format switch
    {
        DisplayFormat.Signed or DisplayFormat.Unsigned or DisplayFormat.Hex
            or DisplayFormat.Binary or DisplayFormat.AsciiHex => 1,
        DisplayFormat.LongABCD or DisplayFormat.LongCDAB or DisplayFormat.LongBADC or DisplayFormat.LongDCBA
            or DisplayFormat.ULongABCD or DisplayFormat.ULongCDAB or DisplayFormat.ULongBADC or DisplayFormat.ULongDCBA
            or DisplayFormat.FloatABCD or DisplayFormat.FloatCDAB or DisplayFormat.FloatBADC or DisplayFormat.FloatDCBA => 2,
        _ => 4
    };

    public static bool SupportsScaling(this DisplayFormat format) => format is
        DisplayFormat.Signed or DisplayFormat.Unsigned or
        DisplayFormat.LongABCD or DisplayFormat.LongCDAB or DisplayFormat.LongBADC or DisplayFormat.LongDCBA or
        DisplayFormat.ULongABCD or DisplayFormat.ULongCDAB or DisplayFormat.ULongBADC or DisplayFormat.ULongDCBA;

    public static string GetDisplayName(this DisplayFormat format) => format switch
    {
        DisplayFormat.Signed => "Signed (16-bit)",
        DisplayFormat.Unsigned => "Unsigned (16-bit)",
        DisplayFormat.Hex => "Hex (16-bit)",
        DisplayFormat.Binary => "Binary (16-bit)",
        DisplayFormat.AsciiHex => "ASCII / Char",
        DisplayFormat.LongABCD => "32-bit Signed AB CD (Big-endian)",
        DisplayFormat.LongCDAB => "32-bit Signed CD AB (Little-endian)",
        DisplayFormat.LongBADC => "32-bit Signed BA DC (Big-endian byte swap)",
        DisplayFormat.LongDCBA => "32-bit Signed DC BA (Little-endian byte swap)",
        DisplayFormat.ULongABCD => "32-bit Unsigned AB CD",
        DisplayFormat.ULongCDAB => "32-bit Unsigned CD AB",
        DisplayFormat.ULongBADC => "32-bit Unsigned BA DC",
        DisplayFormat.ULongDCBA => "32-bit Unsigned DC BA",
        DisplayFormat.FloatABCD => "32-bit Float AB CD",
        DisplayFormat.FloatCDAB => "32-bit Float CD AB",
        DisplayFormat.FloatBADC => "32-bit Float BA DC",
        DisplayFormat.FloatDCBA => "32-bit Float DC BA",
        DisplayFormat.DoubleABCD => "64-bit Double AB CD",
        DisplayFormat.DoubleCDAB => "64-bit Double CD AB",
        DisplayFormat.DoubleBADC => "64-bit Double BA DC",
        DisplayFormat.DoubleDCBA => "64-bit Double DC BA",
        DisplayFormat.Int64ABCD => "64-bit Signed AB CD",
        DisplayFormat.Int64CDAB => "64-bit Signed CD AB",
        DisplayFormat.Int64BADC => "64-bit Signed BA DC",
        DisplayFormat.Int64DCBA => "64-bit Signed DC BA",
        DisplayFormat.UInt64ABCD => "64-bit Unsigned AB CD",
        DisplayFormat.UInt64CDAB => "64-bit Unsigned CD AB",
        DisplayFormat.UInt64BADC => "64-bit Unsigned BA DC",
        DisplayFormat.UInt64DCBA => "64-bit Unsigned DC BA",
        _ => format.ToString()
    };
}

public sealed class ScalingConfig
{
    public bool Enabled { get; set; }
    public bool ShowRaw { get; set; }
    public double RawMin { get; set; } = 0;
    public double RawMax { get; set; } = 1000;
    public double ScaledMin { get; set; } = 0;
    public double ScaledMax { get; set; } = 100;
    public int Precision { get; set; } = 2;
    public string Unit { get; set; } = string.Empty;

    public ScalingConfig Clone() => new()
    {
        Enabled = Enabled,
        ShowRaw = ShowRaw,
        RawMin = RawMin,
        RawMax = RawMax,
        ScaledMin = ScaledMin,
        ScaledMax = ScaledMax,
        Precision = Precision,
        Unit = Unit
    };
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ColorConditionOperator
{
    None,
    Equal,
    NotEqual,
    LessThan,
    LessOrEqual,
    GreaterThan,
    GreaterOrEqual,
    BitwiseAnd16
}

public sealed class ConditionalColorRule
{
    public ColorConditionOperator Operator { get; set; } = ColorConditionOperator.None;
    public double Threshold { get; set; }
    public string ForegroundHex { get; set; } = "#000000";
    public string BackgroundHex { get; set; } = "#FFFFCC";

    public bool Matches(double numericValue, ushort rawWord) => Operator switch
    {
        ColorConditionOperator.Equal => Math.Abs(numericValue - Threshold) < 1e-9,
        ColorConditionOperator.NotEqual => Math.Abs(numericValue - Threshold) >= 1e-9,
        ColorConditionOperator.LessThan => numericValue < Threshold,
        ColorConditionOperator.LessOrEqual => numericValue <= Threshold,
        ColorConditionOperator.GreaterThan => numericValue > Threshold,
        ColorConditionOperator.GreaterOrEqual => numericValue >= Threshold,
        ColorConditionOperator.BitwiseAnd16 => (rawWord & (ushort)Math.Clamp((long)Threshold, 0, 65535)) != 0,
        _ => false
    };

    public ConditionalColorRule Clone() => new()
    {
        Operator = Operator,
        Threshold = Threshold,
        ForegroundHex = ForegroundHex,
        BackgroundHex = BackgroundHex
    };
}

public sealed class ConditionalColorsConfig
{
    public bool Enabled { get; set; }
    public string NormalForegroundHex { get; set; } = "#000000";
    public string NormalBackgroundHex { get; set; } = "#FFFFFF";
    public ConditionalColorRule Rule1 { get; set; } = new() { BackgroundHex = "#FFE0B2" };
    public ConditionalColorRule Rule2 { get; set; } = new() { BackgroundHex = "#FFCDD2" };

    public (string ForegroundHex, string BackgroundHex) Evaluate(double numericValue, ushort rawWord)
    {
        if (!Enabled) return (NormalForegroundHex, NormalBackgroundHex);
        if (Rule2.Matches(numericValue, rawWord)) return (Rule2.ForegroundHex, Rule2.BackgroundHex);
        if (Rule1.Matches(numericValue, rawWord)) return (Rule1.ForegroundHex, Rule1.BackgroundHex);
        return (NormalForegroundHex, NormalBackgroundHex);
    }

    public ConditionalColorsConfig Clone() => new()
    {
        Enabled = Enabled,
        NormalForegroundHex = NormalForegroundHex,
        NormalBackgroundHex = NormalBackgroundHex,
        Rule1 = Rule1.Clone(),
        Rule2 = Rule2.Clone()
    };
}

public sealed class ValueNamesConfig
{
    public bool Enabled { get; set; }
    public Dictionary<long, string> Map { get; set; } = new();

    public static ValueNamesConfig ParseText(string text, bool enabled = true)
    {
        var cfg = new ValueNamesConfig { Enabled = enabled };
        if (string.IsNullOrWhiteSpace(text)) return cfg;

        foreach (string rawLine in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("//") || line.StartsWith('#')) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string keyPart = line[..eq].Trim();
            string valPart = line[(eq + 1)..].Trim();
            if (keyPart.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                long.TryParse(keyPart[2..], System.Globalization.NumberStyles.HexNumber, null, out long hexKey))
            {
                cfg.Map[hexKey] = valPart;
            }
            else if (long.TryParse(keyPart, out long key))
            {
                cfg.Map[key] = valPart;
            }
        }
        return cfg;
    }

    public string ToText() => string.Join(Environment.NewLine, Map.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));

    public ValueNamesConfig Clone() => new()
    {
        Enabled = Enabled,
        Map = new Dictionary<long, string>(Map)
    };
}
