namespace DBI.ModbusPoll.Core;

public sealed record WritePlan(ushort Address, ModbusFunction Function, bool[] Coils, ushort[] Registers);

public static class WritePlanner
{
    public static WritePlan Build(PollBlock block, int[] offsets, string[] values, WriteSafetyService safety)
    {
        if (offsets.Length == 0 || offsets.Length != values.Length)
            throw new ArgumentException("Enter one value per selected address.");
        bool bits = ModbusAddress.IsBitFunction(block.Function);
        var fn = bits ? ModbusFunction.WriteMultipleCoils : ModbusFunction.WriteMultipleRegisters;
        int next = offsets[0];
        List<ushort> words = [];
        List<bool> coils = [];
        for (int i = 0; i < offsets.Length; i++)
        {
            if (offsets[i] != next || next < 0 || next >= block.Quantity)
                throw new ArgumentException("Select consecutive addresses without gaps or overlapping values.");
            var cell = block.GetOrCreateCell(next);
            string value = values[i].Trim();
            if (block.AddressInCell && value.IndexOf(" = ", StringComparison.Ordinal) is var sep && sep >= 0)
                value = value[(sep + 3)..];
            if (cell.Scaling.ShowRaw && value.LastIndexOf(" [raw ", StringComparison.Ordinal) is var raw && raw >= 0)
                value = value[..raw];
            if (bits)
            {
                bool bit = value.ToUpperInvariant() switch
                {
                    "1" or "ON" or "TRUE" or "1 (ON)" => true,
                    "0" or "OFF" or "FALSE" or "0 (OFF)" => false,
                    _ => throw new FormatException($"Invalid coil value '{value}'.")
                };
                safety.ValidateBeforeWrite(cell, bit ? 1 : 0);
                coils.Add(bit);
                next++;
            }
            else
            {
                if (cell.Scaling.Enabled && cell.Scaling.Unit.Length > 0 && value.EndsWith(" " + cell.Scaling.Unit, StringComparison.Ordinal))
                    value = value[..^(cell.Scaling.Unit.Length + 1)];
                ushort[] registers;
                var named = cell.ValueNames.Map.FirstOrDefault(kv => $"{kv.Value} ({kv.Key})" == value);
                if (cell.ValueNames.Enabled && named.Value is not null)
                    registers = ValueCodec.ParseAndEncode(named.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        cell.Format is DisplayFormat.Binary or DisplayFormat.Hex ? DisplayFormat.Unsigned : cell.Format);
                else if (cell.Format == DisplayFormat.AsciiHex && value.EndsWith(')') && value.LastIndexOf('(') is var startHex && startHex >= 0)
                    registers = [Convert.ToUInt16(value[(startHex + 1)..^1].Replace(" ", ""), 16)];
                else registers = ValueCodec.ParseAndEncode(value, cell.Format, cell.Scaling);
                var (_, numeric) = ValueCodec.FormatRegister(registers, 0, cell.Format, cell.Scaling);
                safety.ValidateBeforeWrite(cell, numeric);
                words.AddRange(registers);
                next += registers.Length;
            }
        }
        if (next > block.Quantity) throw new ArgumentException("Values extend beyond this block.");
        int start = block.StartAddress + offsets[0];
        ModbusAddress.ValidateRange(fn, start, next - offsets[0]);
        return new((ushort)start, fn, coils.ToArray(), words.ToArray());
    }
}
