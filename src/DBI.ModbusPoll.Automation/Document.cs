using System.Runtime.InteropServices;
using DBI.ModbusPoll.App;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Automation;

[ComVisible(true), Guid("DA49B5CB-6C72-4829-BBBF-21C542883950"), ProgId("DBIModbusPoll.Document")]
[ClassInterface(ClassInterfaceType.None), ComDefaultInterface(typeof(IPollDocument))]
public sealed class Document : IPollDocument
{
    private readonly Application _app;
    internal PollBlock Block { get; private set; }
    private BlockSnapshot _sample = new();
    private DataWindowForm? _window;
    private WordOrder _order;
    private bool _refresh = true;
    private ModbusSession Session => _app.Session(Block.ConnectionId);
    public Document() : this(Application.Current ?? new Application(), new PollBlock()) { }
    internal Document(Application app, PollBlock block)
    {
        _app = app;
        Block = block;
        if (string.IsNullOrEmpty(block.ConnectionId)) block.ConnectionId = app.ProfileId;
        app.Attach(this);
    }

    public bool ReadResult { get; private set; }
    public int Rows { get => Block.Rows; set { Block.Rows = Math.Max(1, value); UpdateWindow(); } }
    public bool EnableRefresh { get => _refresh; set { _refresh = value; UpdateWindow(); } }
    public string ByteOrder { get => _order.ToString(); set => _order = Enum.Parse<WordOrder>(value, true); }
    public ushort[] URegisters => (ushort[])_sample.Registers.Clone();
    public short[] SRegisters => Array.ConvertAll(_sample.Registers, w => unchecked((short)w));
    public bool[] Coils => (bool[])_sample.Coils.Clone();
    private T[] Decode<T>(int width, Func<ushort[], T> convert) =>
        _sample.Registers.Chunk(width).Where(words => words.Length == width).Select(convert).ToArray();
    public float[] Floats => Decode(2, words => ValueCodec.DecodeFloat32(words, _order));
    public double[] Doubles => Decode(4, words => ValueCodec.DecodeFloat64(words, _order));
    public int[] Ints_32 => Decode(2, words => ValueCodec.DecodeInt32(words, _order));
    public uint[] UInts_32 => Decode(2, words => ValueCodec.DecodeUInt32(words, _order));
    public long[] Ints_64 => Decode(4, words => ValueCodec.DecodeInt64(words, _order));
    public ulong[] UInts_64 => Decode(4, words => ValueCodec.DecodeUInt64(words, _order));
    public void ReadCoils(int unit, int address, int quantity) => Read(ModbusFunction.ReadCoils, unit, address, quantity);
    public void ReadDiscreteInputs(int unit, int address, int quantity) => Read(ModbusFunction.ReadDiscreteInputs, unit, address, quantity);
    public void ReadHoldingRegisters(int unit, int address, int quantity) => Read(ModbusFunction.ReadHoldingRegisters, unit, address, quantity);
    public void ReadInputRegisters(int unit, int address, int quantity) => Read(ModbusFunction.ReadInputRegisters, unit, address, quantity);

    private void Read(ModbusFunction fn, int unit, int address, int quantity)
    {
        ReadResult = false;
        ModbusAddress.ValidateRange(fn, address, quantity);
        Block.Function = fn;
        Block.StartAddress = (ushort)address;
        Block.SlaveId = checked((byte)unit);
        Block.Quantity = (ushort)quantity;
        ushort[] words = [];
        bool[] bits = [];
        var session = Session;
        switch (fn)
        {
            case ModbusFunction.ReadHoldingRegisters: words = session.ReadHoldingRegistersAsync(Block.SlaveId, Block.StartAddress, Block.Quantity, true).GetAwaiter().GetResult(); break;
            case ModbusFunction.ReadInputRegisters: words = session.ReadInputRegistersAsync(Block.SlaveId, Block.StartAddress, Block.Quantity, true).GetAwaiter().GetResult(); break;
            case ModbusFunction.ReadCoils: bits = session.ReadCoilsAsync(Block.SlaveId, Block.StartAddress, Block.Quantity, true).GetAwaiter().GetResult(); break;
            case ModbusFunction.ReadDiscreteInputs: bits = session.ReadDiscreteInputsAsync(Block.SlaveId, Block.StartAddress, Block.Quantity, true).GetAwaiter().GetResult(); break;
        }
        _sample = new BlockSnapshot { BlockId = Block.Id, Registers = words, Coils = bits, Quality = DataQuality.Good };
        ReadResult = true;
        UpdateWindow();
    }

    public void WriteSingleRegister(int unit, int address, int value) => Session.WriteSingleRegisterAsync(checked((byte)unit), checked((ushort)address), checked((ushort)value)).GetAwaiter().GetResult();
    public void WriteSingleCoil(int unit, int address, bool value) => Session.WriteSingleCoilAsync(checked((byte)unit), checked((ushort)address), value).GetAwaiter().GetResult();
    public void WriteMultipleRegisters(int unit, int address, ushort[] values) => Session.WriteMultipleRegistersAsync(checked((byte)unit), checked((ushort)address), values).GetAwaiter().GetResult();
    public void WriteMultipleCoils(int unit, int address, bool[] values) => Session.WriteMultipleCoilsAsync(checked((byte)unit), checked((ushort)address), values).GetAwaiter().GetResult();
    public void SetFormat(int offset, string format) { Cell(offset).Format = Enum.Parse<DisplayFormat>(format, true); UpdateWindow(); }
    public string GetFormat(int offset) => Cell(offset).Format.ToString();
    public void FormatAll(string format) { Block.ApplyFormatToAll(Enum.Parse<DisplayFormat>(format, true)); UpdateWindow(); }
    public void SetName(int offset, string name) { Cell(offset).Name = name; UpdateWindow(); }
    public string GetName(int offset) => Cell(offset).Name;
    private CellConfig Cell(int offset) => offset >= 0 && offset < Block.Quantity ? Block.GetOrCreateCell(offset) : throw new ArgumentOutOfRangeException(nameof(offset));
    public void ColorsSetColors(int offset, int rule, string foreground, string background)
    {
        _ = ColorTranslator.FromHtml(foreground);
        _ = ColorTranslator.FromHtml(background);
        var colors = Cell(offset).ConditionalColors;
        if (rule == 0) { colors.NormalForegroundHex = foreground; colors.NormalBackgroundHex = background; }
        else { var target = Rule(colors, rule); target.ForegroundHex = foreground; target.BackgroundHex = background; }
        colors.Enabled = true;
        UpdateWindow();
    }
    private static ConditionalColorRule Rule(ConditionalColorsConfig colors, int rule) => rule switch
    { 1 => colors.Rule1, 2 => colors.Rule2, _ => throw new ArgumentOutOfRangeException(nameof(rule)) };
    public void ColorsSetRules(int offset, int rule, string op, double threshold)
    {
        var colors = Cell(offset).ConditionalColors;
        var target = Rule(colors, rule);
        target.Operator = Enum.Parse<ColorConditionOperator>(op, true);
        target.Threshold = threshold;
        colors.Enabled = true;
        UpdateWindow();
    }
    public void ColorsClear(int offset) { Cell(offset).ConditionalColors = new(); UpdateWindow(); }
    public void ColorsUpdateCell(int offset) { _ = Cell(offset); UpdateWindow(); }
    public void ShowWindow() => Desktop.Run(() =>
    {
        if (_window is null || _window.IsDisposed)
            _window = new DataWindowForm(Block.Clone(), () => _app.Session(Block.ConnectionId), new(), updated => Block = updated.Clone(), (_, _) => { }, (_, _, _) => { });
        _window.Show();
        _window.UpdateSnapshot(_sample);
    });
    public void CloseWindow() { if (_window is not null) Desktop.Run(() => { _window?.Close(); _window = null; }); }
    private void UpdateWindow()
    {
        if (_window is null || !_refresh) return;
        Desktop.Run(() =>
        {
            if (_window.IsDisposed) return;
            _window.ApplyBlockDefinition(Block.Clone());
            _window.UpdateSnapshot(_sample);
        });
    }
    public void ResizeWindow(int width, int height)
    {
        Block.WindowWidth = width; Block.WindowHeight = height;
        if (_window is not null) Desktop.Run(() => _window.Size = new Size(width, height));
    }
    public void ResizeAllColumns() { if (_window is not null) Desktop.Run(() => _window.Controls.OfType<DataGridView>().Single().AutoResizeColumns()); }
    public void Save(string path) => WorkspaceService.SaveWindow(path, Block);
}
