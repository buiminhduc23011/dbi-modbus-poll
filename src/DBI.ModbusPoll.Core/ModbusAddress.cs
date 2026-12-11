namespace DBI.ModbusPoll.Core;

public enum ModbusFunction : byte
{
    ReadCoils = 1,
    ReadDiscreteInputs = 2,
    ReadHoldingRegisters = 3,
    ReadInputRegisters = 4,
    WriteSingleCoil = 5,
    WriteSingleRegister = 6,
    Diagnostics = 8,
    GetCommEventCounter = 11,
    WriteMultipleCoils = 15,
    WriteMultipleRegisters = 16,
    ReportServerId = 17,
    MaskWriteRegister = 22,
    ReadWriteMultipleRegisters = 23,
    ReadDeviceIdentification = 43
}

public enum AddressDisplayMode
{
    ProtocolBase0,
    PlcBase1,
    FiveDigit,
    SixDigit
}

public static class ModbusAddress
{
    public static int GetMaxQuantity(ModbusFunction function) => function switch
    {
        ModbusFunction.ReadCoils => 2000,
        ModbusFunction.ReadDiscreteInputs => 2000,
        ModbusFunction.ReadHoldingRegisters => 125,
        ModbusFunction.ReadInputRegisters => 125,
        ModbusFunction.WriteSingleCoil => 1,
        ModbusFunction.WriteSingleRegister => 1,
        ModbusFunction.WriteMultipleCoils => 1968,
        ModbusFunction.WriteMultipleRegisters => 123,
        ModbusFunction.ReadWriteMultipleRegisters => 125,
        _ => 125
    };

    public static bool IsBitFunction(ModbusFunction function) =>
        function is ModbusFunction.ReadCoils or ModbusFunction.ReadDiscreteInputs
            or ModbusFunction.WriteSingleCoil or ModbusFunction.WriteMultipleCoils;

    public static bool IsReadFunction(ModbusFunction function) =>
        function is ModbusFunction.ReadCoils or ModbusFunction.ReadDiscreteInputs
            or ModbusFunction.ReadHoldingRegisters or ModbusFunction.ReadInputRegisters;

    public static bool IsWriteFunction(ModbusFunction function) =>
        function is ModbusFunction.WriteSingleCoil or ModbusFunction.WriteSingleRegister
            or ModbusFunction.WriteMultipleCoils or ModbusFunction.WriteMultipleRegisters;

    public static void ValidateRange(ModbusFunction function, int startAddress, int quantity)
    {
        if (startAddress is < 0 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(startAddress), "Address must be between 0 and 65535.");
        int maxQty = GetMaxQuantity(function);
        if (quantity < 1 || quantity > maxQty)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Quantity for FC{(byte)function:D2} must be between 1 and {maxQty}.");
        if (startAddress + quantity > 65536)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Address + quantity cannot exceed 65536.");
    }

    public static bool IsEnronInt32Address(ModbusFunction function, ushort protocolAddress) =>
        function is ModbusFunction.ReadHoldingRegisters or ModbusFunction.WriteSingleRegister or ModbusFunction.WriteMultipleRegisters
        && protocolAddress is >= 5000 and <= 5998;

    public static bool IsEnronFloat32Address(ModbusFunction function, ushort protocolAddress) =>
        function is ModbusFunction.ReadHoldingRegisters or ModbusFunction.WriteSingleRegister or ModbusFunction.WriteMultipleRegisters
        && protocolAddress is >= 7000 and <= 7998;

    public static string Format(ModbusFunction function, ushort protocolAddress, bool plcBase1, bool sixDigit)
    {
        if (!plcBase1 && !sixDigit)
            return protocolAddress.ToString("D5");

        int prefix = function switch
        {
            ModbusFunction.ReadCoils or ModbusFunction.WriteSingleCoil or ModbusFunction.WriteMultipleCoils => 0,
            ModbusFunction.ReadDiscreteInputs => 1,
            ModbusFunction.ReadInputRegisters => 3,
            _ => 4
        };

        if (sixDigit)
            return $"{prefix * 100000 + protocolAddress + 1:D6}";

        if (protocolAddress < 9999)
            return $"{prefix * 10000 + protocolAddress + 1:D5}";

        return $"{prefix * 100000 + protocolAddress + 1:D6}";
    }

    public static ushort Parse(string text, ModbusFunction function, bool plcBase1, bool sixDigit)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new FormatException("Address cannot be empty.");

        string trimmed = text.Trim();
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            uint hex = Convert.ToUInt32(trimmed[2..], 16);
            if (hex > 65535) throw new ArgumentOutOfRangeException(nameof(text), "Address exceeds 65535.");
            return (ushort)hex;
        }

        if (!uint.TryParse(trimmed, out uint raw))
            throw new FormatException($"Invalid address '{text}'.");

        // Auto-detect 5-digit or 6-digit PLC notation (e.g. 40001, 400101, 30001, 10001)
        if (plcBase1 || sixDigit)
        {
            uint offset = raw;
            if (trimmed.Length == 6 && raw >= 100001)
                offset = (raw % 100000) - 1;
            else if (trimmed.Length == 5 && raw >= 10001 && raw <= 49999)
                offset = (raw % 10000) - 1;
            else if (raw >= 1)
                offset = raw - 1;

            if (offset > 65535)
                throw new ArgumentOutOfRangeException(nameof(text), "Converted address exceeds 65535.");
            return (ushort)offset;
        }

        if (raw > 65535)
            throw new ArgumentOutOfRangeException(nameof(text), "Protocol address exceeds 65535.");
        return (ushort)raw;
    }
}
