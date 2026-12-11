using System.Text;
using System.Text.Json;

namespace DBI.ModbusPoll.Core;

public sealed class WriteSafetyPolicy
{
    /// <summary>When false (default), behaves identically to Modbus Poll.</summary>
    public bool RequireWriteEnable { get; set; }
    public bool WriteEnabled { get; set; } = true;
    public bool EnforceMinMax { get; set; }
    public bool VerifyReadBack { get; set; }
    public bool EnableAuditLog { get; set; }
    public string AuditLogPath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DBI", "ModbusPoll", "audit", "write-audit.jsonl");
}

public sealed record WriteAuditEvent(
    DateTimeOffset Timestamp,
    string User,
    string Connection,
    byte SlaveId,
    ModbusFunction Function,
    ushort Address,
    string OldValue,
    string NewValue,
    bool Success,
    bool? ReadBackMatched,
    string? Error);

public sealed class WriteSafetyService
{
    public WriteSafetyPolicy Policy { get; } = new();

    public void ValidateBeforeWrite(CellConfig? cell, double? numericValue)
    {
        if (Policy.RequireWriteEnable && !Policy.WriteEnabled)
            throw new InvalidOperationException("Write is locked by Write Safety Policy. Enable Write Mode first.");

        if (cell is not null && string.Equals(cell.Access, "R", StringComparison.OrdinalIgnoreCase) && Policy.RequireWriteEnable)
            throw new InvalidOperationException($"Register '{cell.Name}' is marked Read-Only.");

        if (Policy.EnforceMinMax && cell is not null && numericValue.HasValue)
        {
            if (cell.Min.HasValue && numericValue.Value < cell.Min.Value)
                throw new ArgumentOutOfRangeException(nameof(numericValue), $"Value {numericValue.Value} is below minimum {cell.Min.Value}.");
            if (cell.Max.HasValue && numericValue.Value > cell.Max.Value)
                throw new ArgumentOutOfRangeException(nameof(numericValue), $"Value {numericValue.Value} exceeds maximum {cell.Max.Value}.");
        }
    }

    public async Task<bool?> VerifyReadBackRegistersAsync(ModbusSession session, byte slaveId, ushort address, ushort[] expected)
    {
        if (!Policy.VerifyReadBack || slaveId == 0) return null;
        ushort[] actual = await session.ReadHoldingRegistersAsync(slaveId, address, (ushort)expected.Length, true).ConfigureAwait(false);
        return actual.AsSpan().SequenceEqual(expected);
    }

    public void RecordAudit(WriteAuditEvent evt)
    {
        if (!Policy.EnableAuditLog) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Policy.AuditLogPath))!);
            string line = JsonSerializer.Serialize(evt, WorkspaceService.JsonOptions);
            File.AppendAllText(Policy.AuditLogPath, line + Environment.NewLine, Encoding.UTF8);
        }
        catch { }
    }
}
