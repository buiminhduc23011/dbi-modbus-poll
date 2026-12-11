using System.Text.Json.Serialization;

namespace DBI.ModbusPoll.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DataQuality
{
    Good,
    Bad,
    Stale,
    Timeout,
    Exception,
    Uncertain
}

public sealed class CellConfig
{
    public int Offset { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Alias { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public DisplayFormat Format { get; set; } = DisplayFormat.Signed;
    public ScalingConfig Scaling { get; set; } = new();
    public ConditionalColorsConfig ConditionalColors { get; set; } = new();
    public ValueNamesConfig ValueNames { get; set; } = new();
    public string? FontFamily { get; set; }
    public float? FontSize { get; set; }
    public string Access { get; set; } = "RW";
    public double? Min { get; set; }
    public double? Max { get; set; }
    public bool Critical { get; set; }

    public CellConfig Clone() => new()
    {
        Offset = Offset,
        Name = Name,
        Alias = Alias,
        Description = Description,
        Unit = Unit,
        Format = Format,
        Scaling = Scaling.Clone(),
        ConditionalColors = ConditionalColors.Clone(),
        ValueNames = ValueNames.Clone(),
        FontFamily = FontFamily,
        FontSize = FontSize,
        Access = Access,
        Min = Min,
        Max = Max,
        Critical = Critical
    };
}

public sealed class PollBlock
{
    public string Id { get; set; } = $"blk-{Guid.NewGuid().ToString("N")[..6]}";
    public string ConnectionId { get; set; } = string.Empty;
    public string Name { get; set; } = "Mbpoll1";
    public byte SlaveId { get; set; } = 1;
    public ModbusFunction Function { get; set; } = ModbusFunction.ReadHoldingRegisters;
    public ushort StartAddress { get; set; } = 0;
    public ushort Quantity { get; set; } = 10;
    public int ScanRateMs { get; set; } = 1000;
    public bool Disabled { get; set; }
    public bool DisableOnError { get; set; }
    public bool HideNameColumns { get; set; }
    public bool AddressInCell { get; set; }
    public bool PlcAddressesBase1 { get; set; }
    public bool SixDigitAddresses { get; set; }
    public bool EnronMode { get; set; }
    public int Rows { get; set; } = 10;
    public DisplayFormat DefaultFormat { get; set; } = DisplayFormat.Signed;
    public Dictionary<int, CellConfig> Cells { get; set; } = new();

    // Window layout persistence
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public int WindowWidth { get; set; } = 520;
    public int WindowHeight { get; set; } = 360;
    public string WindowState { get; set; } = "Normal";

    public CellConfig GetOrCreateCell(int offset)
    {
        if (!Cells.TryGetValue(offset, out var cell))
        {
            var fmt = DefaultFormat;
            if (EnronMode)
            {
                ushort addr = (ushort)(StartAddress + offset);
                if (ModbusAddress.IsEnronInt32Address(Function, addr)) fmt = DisplayFormat.LongABCD;
                else if (ModbusAddress.IsEnronFloat32Address(Function, addr)) fmt = DisplayFormat.FloatABCD;
            }
            cell = new CellConfig { Offset = offset, Format = fmt };
            Cells[offset] = cell;
        }
        return cell;
    }

    public void ApplyFormatToAll(DisplayFormat format)
    {
        DefaultFormat = format;
        foreach (var cell in Cells.Values)
            cell.Format = format;
    }

    public PollBlock Clone()
    {
        var copy = (PollBlock)MemberwiseClone();
        copy.Cells = Cells.ToDictionary(kv => kv.Key, kv => kv.Value.Clone());
        return copy;
    }
}

public sealed class BlockSnapshot
{
    public string BlockId { get; init; } = string.Empty;
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public ushort[] Registers { get; init; } = [];
    public bool[] Coils { get; init; } = [];
    public DataQuality Quality { get; init; } = DataQuality.Uncertain;
    public byte? ExceptionCode { get; init; }
    public string? ErrorMessage { get; init; }
    public double LatencyMs { get; init; }
    public long TxCount { get; init; }
    public long ErrorCount { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DynamicSimulationKind
{
    None,
    Ramp,
    Sine,
    Random,
    Toggle
}

public sealed class DynamicWriteConfig
{
    public bool Enabled { get; set; }
    public byte SlaveId { get; set; } = 1;
    public ushort Address { get; set; }
    public bool IsCoil { get; set; }
    public DynamicSimulationKind Kind { get; set; } = DynamicSimulationKind.Ramp;
    public double MinValue { get; set; } = 0;
    public double MaxValue { get; set; } = 100;
    public double Step { get; set; } = 1;
    public int IntervalMs { get; set; } = 1000;
}
