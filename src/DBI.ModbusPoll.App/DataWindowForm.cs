using System.Drawing.Printing;
using System.Reflection;
using System.Text;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class DataWindowForm : Form
{
    private readonly Label _lblHeader = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 0), BackColor = SystemColors.ControlLight };
    private readonly Label _lblError = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 2, 6, 0), ForeColor = Color.Crimson, BackColor = Color.FromArgb(255, 240, 240), Visible = false, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = Color.White
    };

    private readonly Func<ModbusSession?> _sessionProvider;
    private readonly WriteSafetyService _safety;
    private readonly Action<PollBlock> _onDefinitionChanged;
    private readonly Action<string, string, double> _onChartSample;
    private readonly Action<string, string> _onLinkChart;

    private readonly Dictionary<(string, float), Font> _fonts = [];
    private readonly TextBox _search = new() { PlaceholderText = "Find address, name or value" };
    private readonly ComboBox _quality = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _min = new() { PlaceholderText = "Min", Width = 52 };
    private readonly TextBox _max = new() { PlaceholderText = "Max", Width = 52 };
    private BlockSnapshot? _pendingSnapshot;
    private BlockSnapshot? _latestSnapshot;
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 100 }; // 10 Hz coalescing

    public PollBlock Block { get; private set; }
    public string? FilePath { get; set; }
    public BlockSnapshot? LatestSnapshot => _latestSnapshot;

    public DataWindowForm(
        PollBlock block,
        Func<ModbusSession?> sessionProvider,
        WriteSafetyService safety,
        Action<PollBlock> onDefinitionChanged,
        Action<string, string> onLinkChart,
        Action<string, string, double> onChartSample)
    {
        Block = block;
        _sessionProvider = sessionProvider;
        _safety = safety;
        _onDefinitionChanged = onDefinitionChanged;
        _onLinkChart = onLinkChart;
        _onChartSample = onChartSample;

        EnableDoubleBuffering(_grid);
        SetupColumns();
        SetupContextMenu();
        RebuildRows();
        UpdateTitleAndHeader();

        _grid.CellEndEdit += OnCellEndEdit;
        _grid.CellDoubleClick += OnCellDoubleClick;
        _grid.KeyDown += OnGridKeyDown;
        _grid.KeyPress += (_, e) =>
        {
            if (_grid.CurrentCell?.ColumnIndex != 2 || !(char.IsDigit(e.KeyChar) || e.KeyChar == '-')) return;
            e.Handled = true;
            OpenWriteForRow(GetActiveRowIndex(), e.KeyChar.ToString());
        };

        Controls.Add(_grid);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        _quality.Items.Add("All qualities");
        _quality.Items.AddRange(Enum.GetValues<DataQuality>().Cast<object>().ToArray());
        _quality.SelectedIndex = 0;
        _search.Width = TextRenderer.MeasureText(_search.PlaceholderText, _search.Font).Width + 12;
        _quality.Width = _quality.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), _quality.Font).Width)
            + SystemInformation.VerticalScrollBarWidth + 10;
        filters.Controls.AddRange([_search, _quality, _min, _max]);
        foreach (var field in new[] { _search, _min, _max }) field.TextChanged += (_, _) => RefreshGridFromSnapshot();
        _quality.SelectedIndexChanged += (_, _) => RefreshGridFromSnapshot();
        Controls.Add(filters);
        Controls.Add(_lblError);
        Controls.Add(_lblHeader);
        ClientSizeChanged += (_, _) =>
        {
            _lblHeader.MaximumSize = _lblError.MaximumSize = new Size(ClientSize.Width, 0);
        };

        if (block.WindowWidth > 100 && block.WindowHeight > 100)
            Size = new Size(block.WindowWidth, block.WindowHeight);
        else
            Size = new Size(540, 380);

        if (block.WindowX >= 0 && block.WindowY >= 0)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(block.WindowX, block.WindowY);
        }

        if (Enum.TryParse<FormWindowState>(block.WindowState, out var savedState)) WindowState = savedState;
        _uiTimer.Tick += (_, _) => FlushPendingSnapshot();
        _uiTimer.Start();
        FormClosed += (_, _) =>
        {
            _uiTimer.Dispose();
            foreach (var font in _fonts.Values) font.Dispose();
        };
    }

    private static void EnableDoubleBuffering(DataGridView grid)
    {
        typeof(DataGridView).InvokeMember("DoubleBuffered",
            BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.SetProperty,
            null, grid, [true]);
    }

    private void SetupColumns()
    {
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColAddr", HeaderText = "Address", ReadOnly = true, FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColName", HeaderText = "Alias / Name", ReadOnly = false, FillWeight = 35 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColValue", HeaderText = "Value", ReadOnly = true, FillWeight = 30 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColFormat", HeaderText = "Format", ReadOnly = true, FillWeight = 15 });
    }

    private void ApplyFilter(DataGridViewRow row, string value, double numeric)
    {
        string search = _search.Text.Trim();
        var quality = _latestSnapshot?.Quality ?? DataQuality.Uncertain;
        bool visible = (_quality.SelectedItem is not DataQuality q || q == quality)
            && (!double.TryParse(_min.Text, out double low) || numeric >= low)
            && (!double.TryParse(_max.Text, out double high) || numeric <= high)
            && (search.Length == 0 || value.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.Cells[0].Value?.ToString()?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
                || row.Cells[1].Value?.ToString()?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
        if (row.Visible != visible) row.Visible = visible;
    }

    private void SetupContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Write Value...", null, (_, _) => OpenWriteForSelected());
        menu.Items.Add("Read/Write Definition (F8)...", null, (_, _) => EditDefinition());
        menu.Items.Add(new ToolStripSeparator());

        var formatMenu = new ToolStripMenuItem("Display Format");
        foreach (DisplayFormat fmt in Enum.GetValues<DisplayFormat>())
        {
            var captured = fmt;
            formatMenu.DropDownItems.Add(fmt.GetDisplayName(), null, (_, _) => ApplyFormatToSelection(captured));
        }
        menu.Items.Add(formatMenu);

        menu.Items.Add("Scaling (Ctrl+Shift+S)...", null, (_, _) => ConfigureScaling());
        menu.Items.Add("Conditional Colors (Alt+Shift+C)...", null, (_, _) => ConfigureColors());
        menu.Items.Add("Value Names (Ctrl+Shift+V)...", null, (_, _) => ConfigureValueNames());
        menu.Items.Add("Font...", null, (_, _) => ConfigureFont());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Add to Real-Time Chart", null, (_, _) => LinkSelectedToChart());
        menu.Items.Add("Copy Selection", null, (_, _) => CopySelection());
        menu.Items.Add("Paste Names from Clipboard", null, (_, _) => PasteNames());

        menu.Items.Add("Paste Values...", null, (_, _) => OpenSelection(true));
        var columns = new ToolStripMenuItem("Columns");
        foreach (string name in new[] { "Quality", "Timestamp", "Raw hex" })
        {
            var column = new DataGridViewTextBoxColumn { Name = name, HeaderText = name, Visible = false, ReadOnly = true };
            _grid.Columns.Add(column);
            var toggle = new ToolStripMenuItem(name) { CheckOnClick = true };
            toggle.CheckedChanged += (_, _) => column.Visible = toggle.Checked;
            columns.DropDownItems.Add(toggle);
        }
        foreach (DataGridViewColumn column in _grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        menu.Items.Add(columns);
        _grid.ContextMenuStrip = menu;
    }

    public void ApplyBlockDefinition(PollBlock updated)
    {
        Block = updated;
        RebuildRows();
        UpdateTitleAndHeader();
        _onDefinitionChanged(Block);
    }

    public void EditDefinition()
    {
        using var dlg = new ReadWriteDefinitionDialog(Block);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            ApplyBlockDefinition(dlg.ResultBlock);
    }

    public void UpdateSnapshot(BlockSnapshot snapshot)
    {
        Volatile.Write(ref _pendingSnapshot, snapshot);

        // Emit chart samples immediately from data thread
        if (snapshot.Quality == DataQuality.Good)
        {
            bool isBit = ModbusAddress.IsBitFunction(Block.Function);
            for (int i = 0; i < Block.Quantity; i++)
            {
                string key = $"{Block.Id}:{i}";
                double val = double.NaN;
                if (isBit && i < snapshot.Coils.Length) val = snapshot.Coils[i] ? 1 : 0;
                else if (!isBit && i < snapshot.Registers.Length)
                {
                    var cell = Block.GetOrCreateCell(i);
                    val = ValueCodec.FormatRegister(snapshot.Registers, i, cell.Format, cell.Scaling, cell.ValueNames).NumericValue;
                }
                if (!double.IsNaN(val))
                    _onChartSample(key, $"{Block.Name}[{Block.StartAddress + i}]", val);
            }
        }
    }

    public void SaveLayoutToBlock()
    {
        Block.WindowState = WindowState.ToString();
        if (WindowState == FormWindowState.Normal)
        {
            Block.WindowX = Location.X;
            Block.WindowY = Location.Y;
            Block.WindowWidth = Size.Width;
            Block.WindowHeight = Size.Height;
        }
    }

    public void ApplyFormatToSelection(DisplayFormat format, bool allCells = false)
    {
        if (allCells || _grid.SelectedCells.Count == 0)
        {
            Block.ApplyFormatToAll(format);
        }
        else
        {
            foreach (DataGridViewCell cell in _grid.SelectedCells)
            {
                if (cell.RowIndex >= 0 && cell.RowIndex < Block.Quantity)
                    Block.GetOrCreateCell(cell.RowIndex).Format = format;
            }
        }
        RefreshGridFromSnapshot();
    }

    public void ConfigureScaling()
    {
        int row = GetActiveRowIndex();
        var cell = Block.GetOrCreateCell(row);
        using var dlg = new ScalingDialog(cell.Scaling);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            foreach (int r in GetSelectedRowIndices())
                Block.GetOrCreateCell(r).Scaling = dlg.Result.Clone();
            RefreshGridFromSnapshot();
        }
    }

    public void ConfigureColors()
    {
        int row = GetActiveRowIndex();
        var cell = Block.GetOrCreateCell(row);
        using var dlg = new ConditionalColorsDialog(cell.ConditionalColors);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            foreach (int r in GetSelectedRowIndices())
                Block.GetOrCreateCell(r).ConditionalColors = dlg.Result.Clone();
            RefreshGridFromSnapshot();
        }
    }

    public void ConfigureValueNames()
    {
        int row = GetActiveRowIndex();
        var cell = Block.GetOrCreateCell(row);
        using var dlg = new ValueNamesDialog(cell.ValueNames);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            foreach (int r in GetSelectedRowIndices())
                Block.GetOrCreateCell(r).ValueNames = dlg.Result.Clone();
            RefreshGridFromSnapshot();
        }
    }

    public void ConfigureFont()
    {
        using var dlg = new FontDialog { Font = _grid.DefaultCellStyle.Font ?? Font };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            foreach (int r in GetSelectedRowIndices())
            {
                var cell = Block.GetOrCreateCell(r);
                cell.FontFamily = dlg.Font.FontFamily.Name;
                cell.FontSize = dlg.Font.Size;
            }
            RefreshGridFromSnapshot();
        }
    }

    public void ToggleHideNameColumns()
    {
        Block.HideNameColumns = !Block.HideNameColumns;
        _grid.Columns["ColName"]!.Visible = !Block.HideNameColumns;
    }

    public void ToggleAddressInCell()
    {
        Block.AddressInCell = !Block.AddressInCell;
        RefreshGridFromSnapshot();
    }

    public void TogglePlcAddresses()
    {
        Block.PlcAddressesBase1 = !Block.PlcAddressesBase1;
        RefreshAddresses();
    }

    public void ToggleSixDigitAddresses()
    {
        Block.SixDigitAddresses = !Block.SixDigitAddresses;
        RefreshAddresses();
    }

    public void Print(bool preview)
    {
        using var doc = new PrintDocument { DocumentName = Block.Name };
        int rowIndex = 0;
        doc.PrintPage += (_, e) =>
        {
            float y = e.MarginBounds.Top;
            using var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
            using var bodyFont = new Font("Consolas", 9.5f);
            e.Graphics!.DrawString($"{Block.Name} — Slave {Block.SlaveId}, {Block.Function}, Addr {Block.StartAddress}, Qty {Block.Quantity}", titleFont, Brushes.Black, e.MarginBounds.Left, y);
            y += 28;
            while (rowIndex < _grid.Rows.Count)
            {
                var r = _grid.Rows[rowIndex];
                string line = $"{r.Cells[0].Value,-10} {r.Cells[1].Value,-24} {r.Cells[2].Value,-18} {r.Cells[3].Value}";
                e.Graphics.DrawString(line, bodyFont, Brushes.Black, e.MarginBounds.Left, y);
                y += 18;
                rowIndex++;
                if (y + 20 > e.MarginBounds.Bottom) { e.HasMorePages = true; return; }
            }
            e.HasMorePages = false;
        };

        if (preview)
        {
            using var dlg = new PrintPreviewDialog { Document = doc, Width = 800, Height = 600 };
            dlg.ShowDialog(this);
        }
        else
        {
            using var dlg = new PrintDialog { Document = doc };
            if (dlg.ShowDialog(this) == DialogResult.OK) doc.Print();
        }
    }

    private void RebuildRows()
    {
        _grid.Rows.Clear();
        _grid.Columns["ColName"]!.Visible = !Block.HideNameColumns;
        int count = Math.Max(1, Math.Min(Block.Quantity, Block.Rows > 0 ? Block.Rows : Block.Quantity));
        for (int i = 0; i < count; i++)
        {
            var cell = Block.GetOrCreateCell(i);
            ushort addr = (ushort)(Block.StartAddress + i);
            string addrStr = ModbusAddress.Format(Block.Function, addr, Block.PlcAddressesBase1, Block.SixDigitAddresses);
            _grid.Rows.Add(addrStr, cell.Name, null, ModbusAddress.IsBitFunction(Block.Function) ? "Bit" : cell.Format.ToString());
        }
        RefreshGridFromSnapshot();
    }

    private void RefreshAddresses()
    {
        for (int i = 0; i < _grid.Rows.Count; i++)
        {
            ushort addr = (ushort)(Block.StartAddress + i);
            _grid.Rows[i].Cells[0].Value = ModbusAddress.Format(Block.Function, addr, Block.PlcAddressesBase1, Block.SixDigitAddresses);
        }
        RefreshGridFromSnapshot();
    }

    private void FlushPendingSnapshot()
    {
        var snap = Interlocked.Exchange(ref _pendingSnapshot, null);
        if (snap is null) return;
        _latestSnapshot = snap;
        UpdateTitleAndHeader();
        RefreshGridFromSnapshot();
    }

    private void UpdateTitleAndHeader()
    {
        string fnShort = Block.Function switch
        {
            ModbusFunction.ReadCoils => "01 Coils",
            ModbusFunction.ReadDiscreteInputs => "02 Discrete",
            ModbusFunction.ReadHoldingRegisters => "03 Holding",
            ModbusFunction.ReadInputRegisters => "04 Input",
            _ => Block.Function.ToString()
        };
        Text = $"{Block.Name} [{Block.ConnectionId}] [ID={Block.SlaveId}, {fnShort}, {Block.StartAddress}..{Block.StartAddress + Block.Quantity - 1}]";

        long tx = _latestSnapshot?.TxCount ?? 0;
        long err = _latestSnapshot?.ErrorCount ?? 0;
        double lat = _latestSnapshot?.LatencyMs ?? 0;
        _lblHeader.Text = $"Tx = {tx}   Err = {err}   ID = {Block.SlaveId}   SR = {Block.ScanRateMs}ms   Latency = {lat:F1}ms";

        if (Block.Disabled)
        {
            _lblError.Text = "Read/Write Disabled";
            _lblError.Visible = true;
        }
        else if (_latestSnapshot is { Quality: not DataQuality.Good } s && !string.IsNullOrEmpty(s.ErrorMessage))
        {
            _lblError.Text = $"{s.Quality}: {s.ErrorMessage}";
            _lblError.Visible = true;
        }
        else
        {
            _lblError.Visible = false;
        }
    }

    private void RefreshGridFromSnapshot()
    {
        bool awaitingFirstRead = _latestSnapshot is null or { Quality: DataQuality.Stale, TxCount: 0, ErrorCount: 0 };
        bool isBit = ModbusAddress.IsBitFunction(Block.Function);
        for (int i = 0; i < _grid.Rows.Count; i++)
        {
            var row = _grid.Rows[i];
            var cell = Block.GetOrCreateCell(i);
            row.Cells[3].Value = isBit ? "Bit" : cell.Format.ToString();

            Font? font = null;
            if (cell.FontFamily is { Length: > 0 } family && cell.FontSize is > 0 and < 1000)
            {
                var key = (family, cell.FontSize.Value);
                if (!_fonts.TryGetValue(key, out font)) _fonts[key] = font = new Font(family, key.Value);
            }
            if (row.Cells[2].Style.Font != font) row.Cells[2].Style.Font = font;
            var quality = _latestSnapshot?.Quality ?? DataQuality.Uncertain;
            row.Cells["Quality"].Value = quality.ToString();
            row.Cells["Timestamp"].Value = _latestSnapshot?.Timestamp.ToLocalTime().ToString("HH:mm:ss.fff");
            row.Cells[2].ToolTipText = awaitingFirstRead ? "Waiting for the first read. Zero is a placeholder." : "";
            if (_latestSnapshot is null || quality != DataQuality.Good)
            {
                string placeholder = awaitingFirstRead ? "0" : "--";
                row.Cells[2].Value = placeholder;
                row.Cells["Raw hex"].Value = "";
                row.Cells[2].Style.ForeColor = Color.Gray;
                row.Cells[2].Style.BackColor = Color.Empty;
                ApplyFilter(row, placeholder, double.NaN);
                continue;
            }

            string display;
            double numeric = 0;
            ushort rawWord = 0;

            if (isBit)
            {
                bool bit = i < _latestSnapshot.Coils.Length && _latestSnapshot.Coils[i];
                display = bit ? "1 (ON)" : "0 (OFF)";
                numeric = bit ? 1 : 0;
                rawWord = (ushort)(bit ? 1 : 0);
            }
            else if (i < _latestSnapshot.Registers.Length)
            {
                rawWord = _latestSnapshot.Registers[i];
                (display, numeric) = ValueCodec.FormatRegister(_latestSnapshot.Registers, i, cell.Format, cell.Scaling, cell.ValueNames);
            }
            else
            {
                display = "--";
            }

            if (!isBit && cell.Scaling.Enabled && cell.Scaling.ShowRaw) display += $" [raw {rawWord:X4}]";
            if (Block.AddressInCell)
                display = $"{row.Cells[0].Value} = {display}";

            row.Cells["Raw hex"].Value = isBit ? rawWord.ToString("X1") : i >= _latestSnapshot.Registers.Length ? "" :
                string.Join(" ", _latestSnapshot.Registers.AsSpan(i, Math.Min(cell.Format.RegisterWidth(), _latestSnapshot.Registers.Length - i)).ToArray().Select(w => w.ToString("X4")));
            row.Cells[2].Value = display;
            ApplyFilter(row, display, numeric);

            var (fgHex, bgHex) = cell.ConditionalColors.Evaluate(numeric, rawWord);
            try
            {
                row.Cells[2].Style.ForeColor = _latestSnapshot.Quality == DataQuality.Stale ? Color.Gray : ColorTranslator.FromHtml(fgHex);
                row.Cells[2].Style.BackColor = ColorTranslator.FromHtml(bgHex);
            }
            catch { }
        }
    }

    private void OnCellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.ColumnIndex == 1 && e.RowIndex >= 0 && e.RowIndex < Block.Quantity)
            Block.GetOrCreateCell(e.RowIndex).Name = _grid.Rows[e.RowIndex].Cells[1].Value?.ToString() ?? string.Empty;
    }

    private void OnCellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0 && e.ColumnIndex != 1)
            OpenWriteForRow(e.RowIndex, null);
    }

    private void OnGridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C) { CopySelection(); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.V) { if (_grid.CurrentCell?.ColumnIndex == 1) PasteNames(); else OpenSelection(true); e.SuppressKeyPress = true; }
        else if (e.KeyCode == Keys.Enter && _grid.CurrentCell is { ColumnIndex: not 1 } c)
        {
            OpenWriteForSelected();
            e.Handled = true;
        }
    }

    public void OpenWriteForSelected() => OpenSelection(false);

    private void OpenSelection(bool paste)
    {
        int[] offsets = GetSelectedRowIndices().Where(i => _grid.Rows[i].Visible).Order().ToArray();
        if (offsets.Length == 0) return;
        if (offsets.Length == 1 && !paste) { OpenWriteForRow(offsets[0], null); return; }
        bool bits = ModbusAddress.IsBitFunction(Block.Function);
        for (int i = 1; i < offsets.Length; i++)
        {
            int width = bits ? 1 : Block.GetOrCreateCell(offsets[i - 1]).Format.RegisterWidth();
            if (offsets[i] != offsets[i - 1] + width)
            {
                MessageBox.Show(this, "Select consecutive values without gaps or overlap.", "Write");
                return;
            }
        }
        var session = _sessionProvider();
        if (session?.IsConnected != true) { MessageBox.Show(this, "Connect before writing.", "Write"); return; }
        string[] current = offsets.Select(i => _grid.Rows[i].Cells[2].Value?.ToString() ?? "--").ToArray();
        if (Block.AddressInCell)
            current = current.Select(v => v.Contains(" = ") ? v[(v.IndexOf(" = ", StringComparison.Ordinal) + 3)..] : v).ToArray();
        string[] inputs = paste ? Clipboard.GetText().TrimEnd('\r', '\n').Replace("\r", "").Split(['\n', '\t']) : current;
        if (inputs.Length != offsets.Length) { MessageBox.Show(this, "Clipboard must contain one value per selected address.", "Paste"); return; }
        using var dialog = new WriteDialog(session, _safety, Block.SlaveId, checked((ushort)(Block.StartAddress + offsets[0])),
            bits, Block.GetOrCreateCell(offsets[0]).Format, string.Join(Environment.NewLine, current),
            initialTypedChar: string.Join(Environment.NewLine, inputs), selection: Block, offsets: offsets);
        dialog.ShowDialog(this);
    }

    private void OpenWriteForRow(int rowIndex, string? initialChar)
    {
        if (rowIndex < 0 || rowIndex >= Block.Quantity) return;
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            MessageBox.Show(this, "Not connected. Press F3 to connect.", "Write", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var cell = Block.GetOrCreateCell(rowIndex);
        ushort addr = (ushort)(Block.StartAddress + rowIndex);
        bool isBit = ModbusAddress.IsBitFunction(Block.Function);
        string currentVal = _grid.Rows[rowIndex].Cells[2].Value?.ToString() ?? "0";
        if (Block.AddressInCell && currentVal.IndexOf(" = ", StringComparison.Ordinal) is var sep && sep >= 0)
            currentVal = currentVal[(sep + 3)..];
        if (isBit && _latestSnapshot is { Quality: DataQuality.Good } snap && rowIndex < snap.Coils.Length)
            currentVal = snap.Coils[rowIndex] ? "1" : "0";

        using var dlg = new WriteDialog(session, _safety, Block.SlaveId, addr, isBit, cell.Format, currentVal, cell, initialChar);
        dlg.ShowDialog(this);
    }

    private void LinkSelectedToChart()
    {
        int row = GetActiveRowIndex();
        var cell = Block.GetOrCreateCell(row);
        string title = string.IsNullOrWhiteSpace(cell.Name) ? $"{Block.Name}[{Block.StartAddress + row}]" : cell.Name;
        _onLinkChart($"{Block.Id}:{row}", title);
    }

    private void CopySelection()
    {
        if (_grid.GetCellCount(DataGridViewElementStates.Selected) == 0) return;
        var data = _grid.GetClipboardContent();
        if (data is not null) Clipboard.SetDataObject(data);
    }

    private void PasteNames()
    {
        if (!Clipboard.ContainsText()) return;
        string[] lines = Clipboard.GetText().Split(["\r\n", "\n"], StringSplitOptions.None);
        int start = GetActiveRowIndex();
        for (int i = 0; i < lines.Length && start + i < _grid.Rows.Count; i++)
        {
            string name = lines[i].Split('\t')[0].Trim();
            Block.GetOrCreateCell(start + i).Name = name;
            _grid.Rows[start + i].Cells[1].Value = name;
        }
    }

    private int GetActiveRowIndex() => _grid.CurrentCell?.RowIndex is >= 0 and int idx ? idx : 0;

    private IEnumerable<int> GetSelectedRowIndices()
    {
        var set = new HashSet<int>();
        foreach (DataGridViewCell cell in _grid.SelectedCells)
            if (cell.RowIndex >= 0 && cell.RowIndex < Block.Quantity) set.Add(cell.RowIndex);
        if (set.Count == 0) set.Add(GetActiveRowIndex());
        return set;
    }
}
