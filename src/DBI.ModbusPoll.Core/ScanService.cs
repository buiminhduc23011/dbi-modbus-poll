using System.Text;
using DBI.Drivers.Modbus.Exceptions;

namespace DBI.ModbusPoll.Core;

public sealed record AddressScanEntry(ushort Address, bool Success, string Value, string Status);
public sealed record SlaveScanEntry(byte SlaveId, bool Responded, string Status, double LatencyMs);

public static class ScanService
{
    public static async Task<List<AddressScanEntry>> ScanAddressesAsync(
        ModbusSession session,
        byte slaveId,
        ModbusFunction function,
        ushort startAddress,
        ushort endAddress,
        IProgress<(int Done, int Total, AddressScanEntry Latest)>? progress = null,
        CancellationToken ct = default)
    {
        if (endAddress < startAddress)
            throw new ArgumentException("End address must be >= start address.");

        var results = new List<AddressScanEntry>();
        int total = endAddress - startAddress + 1;
        int done = 0;

        for (int addr = startAddress; addr <= endAddress; addr++)
        {
            ct.ThrowIfCancellationRequested();
            AddressScanEntry entry;
            try
            {
                string val = function switch
                {
                    ModbusFunction.ReadCoils => (await session.ReadCoilsAsync(slaveId, (uint)addr, 1, true, ct).ConfigureAwait(false))[0] ? "1" : "0",
                    ModbusFunction.ReadDiscreteInputs => (await session.ReadDiscreteInputsAsync(slaveId, (uint)addr, 1, true, ct).ConfigureAwait(false))[0] ? "1" : "0",
                    ModbusFunction.ReadInputRegisters => (await session.ReadInputRegistersAsync(slaveId, (uint)addr, 1, true, ct).ConfigureAwait(false))[0].ToString(),
                    _ => (await session.ReadHoldingRegistersAsync(slaveId, (uint)addr, 1, true, ct).ConfigureAwait(false))[0].ToString()
                };
                entry = new AddressScanEntry((ushort)addr, true, val, "OK");
            }
            catch (ModbusProtocolException pex)
            {
                entry = new AddressScanEntry((ushort)addr, false, "", $"Exception 0x{pex.ExceptionCode:X2}: {pex.Description}");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                entry = new AddressScanEntry((ushort)addr, false, "", ex.Message);
            }

            results.Add(entry);
            done++;
            progress?.Report((done, total, entry));
        }

        return results;
    }

    public static async Task<List<SlaveScanEntry>> ScanSlavesAsync(
        ModbusSession session,
        byte startId,
        byte endId,
        ModbusFunction probeFunction = ModbusFunction.ReadHoldingRegisters,
        ushort probeAddress = 0,
        IProgress<(int Done, int Total, SlaveScanEntry Latest)>? progress = null,
        CancellationToken ct = default)
    {
        if (endId < startId)
            throw new ArgumentException("End Slave ID must be >= start Slave ID.");

        var results = new List<SlaveScanEntry>();
        int total = endId - startId + 1;
        int done = 0;

        for (int id = startId; id <= endId; id++)
        {
            ct.ThrowIfCancellationRequested();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SlaveScanEntry entry;
            try
            {
                switch (probeFunction)
                {
                    case ModbusFunction.ReadCoils:
                        await session.ReadCoilsAsync((byte)id, probeAddress, 1, true, ct).ConfigureAwait(false);
                        break;
                    case ModbusFunction.ReadDiscreteInputs:
                        await session.ReadDiscreteInputsAsync((byte)id, probeAddress, 1, true, ct).ConfigureAwait(false);
                        break;
                    case ModbusFunction.ReadInputRegisters:
                        await session.ReadInputRegistersAsync((byte)id, probeAddress, 1, true, ct).ConfigureAwait(false);
                        break;
                    default:
                        await session.ReadHoldingRegistersAsync((byte)id, probeAddress, 1, true, ct).ConfigureAwait(false);
                        break;
                }
                sw.Stop();
                entry = new SlaveScanEntry((byte)id, true, "OK", sw.Elapsed.TotalMilliseconds);
            }
            catch (ModbusProtocolException pex)
            {
                sw.Stop();
                // A Modbus exception still proves the slave exists on the bus!
                entry = new SlaveScanEntry((byte)id, true, $"Responded (Exception 0x{pex.ExceptionCode:X2})", sw.Elapsed.TotalMilliseconds);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                sw.Stop();
                entry = new SlaveScanEntry((byte)id, false, ex.Message, sw.Elapsed.TotalMilliseconds);
            }

            results.Add(entry);
            done++;
            progress?.Report((done, total, entry));
        }

        return results;
    }

    public static void ExportAddressScanCsv(string path, IEnumerable<AddressScanEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Address,Success,Value,Status");
        foreach (var e in entries)
            sb.AppendLine($"{e.Address},{e.Success},{e.Value},\"{e.Status.Replace("\"", "\"\"")}\"");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    public static void ExportSlaveScanCsv(string path, IEnumerable<SlaveScanEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("SlaveId,Responded,LatencyMs,Status");
        foreach (var e in entries)
            sb.AppendLine($"{e.SlaveId},{e.Responded},{e.LatencyMs:F1},\"{e.Status.Replace("\"", "\"\"")}\"");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }
}
