using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DBI.ModbusPoll.Core;

public sealed record ChartSeriesConfig(string Key, string Title, int ColorArgb, bool RightAxis, double Offset, bool Visible);

public sealed class ChartConfig
{
    public bool Open { get; set; }
    public bool WhiteBackground { get; set; } = true;
    public bool AutoPan { get; set; } = true;
    public double WindowSeconds { get; set; } = 60;
    public List<ChartSeriesConfig> Series { get; set; } = [];
}

public sealed class LogSettings
{
    public TextLogConfig? Text { get; set; }
    public int ExcelMaxRows { get; set; } = 100_000;
    public string? ExcelPath { get; set; }
}

public sealed class WorkspaceDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = $"ws-{Guid.NewGuid().ToString("N")[..6]}";
    public string Name { get; set; } = "Untitled Workspace";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ConnectionProfile> Connections { get; set; } = [];
    public List<PollBlock> Blocks { get; set; } = [];
    public ChartConfig? Chart { get; set; }
    public LogSettings Logs { get; set; } = new();
    public string Language { get; set; } = "vi";
}

public sealed class WindowDocument
{
    public int SchemaVersion { get; set; } = 1;
    public PollBlock Block { get; set; } = new();
}

public sealed class DeviceProfileRegister
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Function { get; set; } = 3;
    public int Address { get; set; }
    public string Type { get; set; } = "int16";
    public string Unit { get; set; } = string.Empty;
    public string Access { get; set; } = "R";
    public int Precision { get; set; } = 2;
    public double? Min { get; set; }
    public double? Max { get; set; }
    public bool Critical { get; set; }
    public string? Description { get; set; }
    public Dictionary<string, string>? Enum { get; set; }
}

public sealed class DeviceProfile
{
    public int SchemaVersion { get; set; } = 1;
    public string ProfileId { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Name { get; set; } = string.Empty;
    public string Vendor { get; set; } = "DBI";
    public string Description { get; set; } = string.Empty;
    public List<DeviceProfileRegister> Registers { get; set; } = [];
}

public sealed class ModbusSlaveExportDocument
{
    public int SchemaVersion { get; set; } = 1;
    public byte SlaveId { get; set; } = 1;
    public ModbusFunction Function { get; set; } = ModbusFunction.ReadHoldingRegisters;
    public ushort StartAddress { get; set; }
    public ushort Quantity { get; set; }
    public ushort[] Registers { get; set; } = [];
    public bool[] Coils { get; set; } = [];
    public Dictionary<int, string> Names { get; set; } = new();
    public Dictionary<int, DisplayFormat> Formats { get; set; } = new();
}

public static class WorkspaceService
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void SaveWorkspace(string path, WorkspaceDocument doc)
    {
        doc.UpdatedAt = DateTimeOffset.UtcNow;
        string json = JsonSerializer.Serialize(doc, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, json, Encoding.UTF8);
    }

    public static WorkspaceDocument LoadWorkspace(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<WorkspaceDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid workspace file.");
    }

    public static void SaveWindow(string path, PollBlock block)
    {
        var doc = new WindowDocument { Block = block };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(doc, JsonOptions), Encoding.UTF8);
    }

    public static PollBlock LoadWindow(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        var doc = JsonSerializer.Deserialize<WindowDocument>(json, JsonOptions);
        return doc?.Block ?? throw new InvalidDataException("Invalid window file.");
    }

    public static void ExportCsv(string path, PollBlock block, BlockSnapshot? snapshot, char delimiter = ',')
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(delimiter, "Address", "PLC_Address", "Name", "Value", "Raw", "Format", "Quality"));

        bool isBit = ModbusAddress.IsBitFunction(block.Function);
        for (int i = 0; i < block.Quantity; i++)
        {
            ushort addr = (ushort)(block.StartAddress + i);
            string plcAddr = ModbusAddress.Format(block.Function, addr, plcBase1: true, sixDigit: block.SixDigitAddresses);
            var cell = block.GetOrCreateCell(i);
            string val = "--";
            string raw = "";
            if (snapshot is not null)
            {
                if (isBit && i < snapshot.Coils.Length)
                {
                    val = snapshot.Coils[i] ? "1" : "0";
                    raw = val;
                }
                else if (!isBit && i < snapshot.Registers.Length)
                {
                    val = ValueCodec.FormatRegister(snapshot.Registers, i, cell.Format, cell.Scaling, cell.ValueNames).Text;
                    raw = $"0x{snapshot.Registers[i]:X4}";
                }
            }
            sb.AppendLine(string.Join(delimiter,
                addr.ToString(CultureInfo.InvariantCulture),
                plcAddr,
                EscapeCsv(cell.Name, delimiter),
                EscapeCsv(val, delimiter),
                raw,
                cell.Format.ToString(),
                snapshot?.Quality.ToString() ?? "Uncertain"));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    public static void ExportMbs(string path, PollBlock block, BlockSnapshot? snapshot)
    {
        var doc = new ModbusSlaveExportDocument
        {
            SlaveId = block.SlaveId,
            Function = block.Function,
            StartAddress = block.StartAddress,
            Quantity = block.Quantity,
            Registers = snapshot?.Registers ?? new ushort[block.Quantity],
            Coils = snapshot?.Coils ?? new bool[block.Quantity],
            Names = block.Cells.Where(kv => !string.IsNullOrWhiteSpace(kv.Value.Name)).ToDictionary(kv => kv.Key, kv => kv.Value.Name),
            Formats = block.Cells.ToDictionary(kv => kv.Key, kv => kv.Value.Format)
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(doc, JsonOptions), Encoding.UTF8);
    }

    public static ModbusSlaveExportDocument LoadMbs(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<ModbusSlaveExportDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid .mbs file.");
    }

    public static DeviceProfile LoadDeviceProfile(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<DeviceProfile>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid device profile JSON.");
    }

    public static List<PollBlock> BuildBlocksFromProfile(DeviceProfile profile, string connectionId, byte slaveId = 1)
    {
        var blocks = new List<PollBlock>();
        foreach (var group in profile.Registers.GroupBy(r => r.Function))
        {
            var ordered = group.OrderBy(r => r.Address).ToList();
            if (ordered.Count == 0) continue;
            int minAddr = ordered[0].Address;
            int maxAddr = ordered.Max(r => r.Address + TypeToWidth(r.Type));
            ushort qty = (ushort)Math.Clamp(maxAddr - minAddr, 1, ModbusAddress.GetMaxQuantity((ModbusFunction)group.Key));

            var block = new PollBlock
            {
                ConnectionId = connectionId,
                Name = $"{profile.Name} (FC{group.Key:D2})",
                SlaveId = slaveId,
                Function = (ModbusFunction)group.Key,
                StartAddress = (ushort)minAddr,
                Quantity = qty,
                Rows = qty
            };

            foreach (var reg in ordered)
            {
                int offset = reg.Address - minAddr;
                if (offset < 0 || offset >= qty) continue;
                var cell = block.GetOrCreateCell(offset);
                cell.Name = reg.Name;
                cell.Alias = reg.Key;
                cell.Unit = reg.Unit;
                cell.Access = reg.Access;
                cell.Min = reg.Min;
                cell.Max = reg.Max;
                cell.Critical = reg.Critical;
                cell.Description = reg.Description ?? string.Empty;
                cell.Format = ParseProfileType(reg.Type);
                if (reg.Enum is { Count: > 0 })
                {
                    cell.ValueNames.Enabled = true;
                    foreach (var kv in reg.Enum)
                        if (long.TryParse(kv.Key, out long k)) cell.ValueNames.Map[k] = kv.Value;
                }
            }
            blocks.Add(block);
        }
        return blocks;
    }

    private static int TypeToWidth(string type) => type.ToLowerInvariant() switch
    {
        "int32" or "uint32" or "float32" => 2,
        "int64" or "uint64" or "float64" => 4,
        _ => 1
    };

    private static DisplayFormat ParseProfileType(string type) => type.ToLowerInvariant() switch
    {
        "uint16" => DisplayFormat.Unsigned,
        "int32" => DisplayFormat.LongABCD,
        "uint32" => DisplayFormat.ULongABCD,
        "float32" => DisplayFormat.FloatABCD,
        "int64" => DisplayFormat.Int64ABCD,
        "uint64" => DisplayFormat.UInt64ABCD,
        "float64" => DisplayFormat.DoubleABCD,
        "hex" => DisplayFormat.Hex,
        "bitset" or "binary" => DisplayFormat.Binary,
        _ => DisplayFormat.Signed
    };

    private static string EscapeCsv(string value, char delimiter)
    {
        if (value.Contains(delimiter) || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
