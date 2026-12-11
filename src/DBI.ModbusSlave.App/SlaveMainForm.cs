using DBI.ModbusPoll.Core;

namespace DBI.ModbusSlave.App;

public sealed class SlaveMainForm : Form
{
    private readonly ModbusSlaveServer _server = new();
    private readonly ComboBox _cmbMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly NumericUpDown _numPort = new() { Minimum = 1, Maximum = 65535, Value = 502, Width = 75 };
    private readonly Button _btnToggleServer = new() { Text = "Start Server", Width = 100 };
    private readonly ComboBox _cmbException = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
    private readonly NumericUpDown _numDelay = new() { Minimum = 0, Maximum = 10000, Value = 0, Width = 70 };
    private readonly CheckBox _chkSim = new() { Text = "Auto-Simulate HR[0..9]", AutoSize = true };

    private readonly DataGridView _gridHr = CreateRegisterGrid();
    private readonly DataGridView _gridIr = CreateRegisterGrid();
    private readonly DataGridView _gridCoils = CreateBitGrid();
    private readonly DataGridView _gridDi = CreateBitGrid();
    private readonly ListBox _lstTraffic = new() { Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
    private readonly ToolStripStatusLabel _lblStatus = new("Server Stopped");

    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer _simTimer = new() { Interval = 500 };
    private int _simTick;
    private bool _suppressCellEdit;

    public SlaveMainForm()
    {
        Text = "DBI Modbus Slave Simulator";
        Size = new Size(920, 620);

        BuildMenuAndControls();
        PopulateInitialRows();

        _server.Traffic += (_, rec) =>
        {
            if (IsDisposed) return;
            BeginInvoke(() =>
            {
                if (_lstTraffic.Items.Count > 2000) _lstTraffic.Items.RemoveAt(0);
                _lstTraffic.Items.Add($"{rec.Timestamp.ToLocalTime():HH:mm:ss.fff} {(rec.IsTransmit ? "Tx" : "Rx")}: {rec.Hex}");
                _lstTraffic.TopIndex = _lstTraffic.Items.Count - 1;
            });
        };

        _refreshTimer.Tick += (_, _) => SyncGridsFromStore();
        _refreshTimer.Start();

        _simTimer.Tick += (_, _) => StepSimulation();
        FormClosing += async (_, _) =>
        {
            _refreshTimer.Stop();
            _simTimer.Stop();
            await _server.DisposeAsync();
        };
    }

    private void BuildMenuAndControls()
    {
        var menu = new MenuStrip();
        var mFile = new ToolStripMenuItem("&File");
        mFile.DropDownItems.Add("Import .mbs from Modbus Poll...", null, (_, _) => ImportMbs());
        mFile.DropDownItems.Add("Export Holding Registers .mbs...", null, (_, _) => ExportMbs());
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add("Exit", null, (_, _) => Close());
        menu.Items.Add(mFile);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(8, 6, 8, 4) };
        _cmbMode.Items.AddRange([ModbusTransportType.Tcp, ModbusTransportType.Udp, ModbusTransportType.RtuOverTcp]);
        _cmbMode.SelectedIndex = 0;

        _cmbException.Items.AddRange([
            "No Forced Exception",
            "0x01 Illegal Function",
            "0x02 Illegal Data Address",
            "0x03 Illegal Data Value",
            "0x04 Server Device Failure",
            "0x06 Server Device Busy"
        ]);
        _cmbException.SelectedIndex = 0;
        _cmbException.SelectedIndexChanged += (_, _) =>
        {
            _server.Store.ForcedExceptionCode = _cmbException.SelectedIndex switch
            {
                1 => 0x01,
                2 => 0x02,
                3 => 0x03,
                4 => 0x04,
                5 => 0x06,
                _ => null
            };
        };

        _numDelay.ValueChanged += (_, _) => _server.Store.ArtificialDelayMs = (int)_numDelay.Value;
        _chkSim.CheckedChanged += (_, _) => { if (_chkSim.Checked) _simTimer.Start(); else _simTimer.Stop(); };
        _btnToggleServer.Click += (_, _) => ToggleServer();

        top.Controls.AddRange([
            new Label { Text = "Mode:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, _cmbMode,
            new Label { Text = "Port:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numPort,
            _btnToggleServer,
            new Label { Text = "Inject:", AutoSize = true, Padding = new Padding(8, 5, 0, 0) }, _cmbException,
            new Label { Text = "Delay(ms):", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numDelay,
            _chkSim
        ]);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 360 };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(MakeTab("Holding Registers (4x)", _gridHr));
        tabs.TabPages.Add(MakeTab("Input Registers (3x)", _gridIr));
        tabs.TabPages.Add(MakeTab("Coils (0x)", _gridCoils));
        tabs.TabPages.Add(MakeTab("Discrete Inputs (1x)", _gridDi));
        split.Panel1.Controls.Add(tabs);

        var grpTraffic = new GroupBox { Text = "Live Traffic", Dock = DockStyle.Fill };
        grpTraffic.Controls.Add(_lstTraffic);
        split.Panel2.Controls.Add(grpTraffic);

        var status = new StatusStrip();
        status.Items.Add(_lblStatus);

        _gridHr.CellEndEdit += (_, e) => OnRegEdit(_gridHr, e.RowIndex, true);
        _gridIr.CellEndEdit += (_, e) => OnRegEdit(_gridIr, e.RowIndex, false);
        _gridCoils.CellEndEdit += (_, e) => OnBitEdit(_gridCoils, e.RowIndex, true);
        _gridDi.CellEndEdit += (_, e) => OnBitEdit(_gridDi, e.RowIndex, false);

        Controls.Add(split);
        Controls.Add(top);
        Controls.Add(status);
        Controls.Add(menu);
        MainMenuStrip = menu;
    }

    private static TabPage MakeTab(string title, Control child)
    {
        var page = new TabPage(title);
        page.Controls.Add(child);
        return page;
    }

    private static DataGridView CreateRegisterGrid()
    {
        var g = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Address", ReadOnly = true });
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Unsigned (Editable)", ReadOnly = false });
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Signed", ReadOnly = true });
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Hex", ReadOnly = true });
        return g;
    }

    private static DataGridView CreateBitGrid()
    {
        var g = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Address", ReadOnly = true });
        g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Value (0/1 Editable)", ReadOnly = false });
        return g;
    }

    private void PopulateInitialRows()
    {
        for (int i = 0; i < 100; i++)
        {
            _gridHr.Rows.Add(i, 0, 0, "0x0000");
            _gridIr.Rows.Add(i, 0, 0, "0x0000");
            _gridCoils.Rows.Add(i, 0);
            _gridDi.Rows.Add(i, 0);
        }
    }

    private void ToggleServer()
    {
        if (_server.IsRunning)
        {
            _server.Stop();
            _btnToggleServer.Text = "Start Server";
            _lblStatus.Text = "Server Stopped";
        }
        else
        {
            try
            {
                var mode = (ModbusTransportType)_cmbMode.SelectedItem!;
                _server.Start((int)_numPort.Value, mode);
                _btnToggleServer.Text = "Stop Server";
                _lblStatus.Text = $"Listening on {mode} port {_server.ListeningPort}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Start Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void SyncGridsFromStore()
    {
        _suppressCellEdit = true;
        try
        {
            for (int i = 0; i < 100; i++)
            {
                if (!_gridHr.IsCurrentCellInEditMode)
                {
                    ushort hr = _server.Store.HoldingRegisters[i];
                    _gridHr.Rows[i].Cells[1].Value = hr;
                    _gridHr.Rows[i].Cells[2].Value = unchecked((short)hr);
                    _gridHr.Rows[i].Cells[3].Value = $"0x{hr:X4}";
                }
                if (!_gridIr.IsCurrentCellInEditMode)
                {
                    ushort ir = _server.Store.InputRegisters[i];
                    _gridIr.Rows[i].Cells[1].Value = ir;
                    _gridIr.Rows[i].Cells[2].Value = unchecked((short)ir);
                    _gridIr.Rows[i].Cells[3].Value = $"0x{ir:X4}";
                }
                if (!_gridCoils.IsCurrentCellInEditMode)
                    _gridCoils.Rows[i].Cells[1].Value = _server.Store.Coils[i] ? 1 : 0;
                if (!_gridDi.IsCurrentCellInEditMode)
                    _gridDi.Rows[i].Cells[1].Value = _server.Store.DiscreteInputs[i] ? 1 : 0;
            }
        }
        finally { _suppressCellEdit = false; }
    }

    private void OnRegEdit(DataGridView grid, int row, bool holding)
    {
        if (_suppressCellEdit || row < 0) return;
        string s = grid.Rows[row].Cells[1].Value?.ToString() ?? "0";
        if (ushort.TryParse(s, out ushort val))
        {
            if (holding) _server.Store.SetHoldingRegister((ushort)row, val);
            else _server.Store.SetInputRegister((ushort)row, val);
        }
    }

    private void OnBitEdit(DataGridView grid, int row, bool coil)
    {
        if (_suppressCellEdit || row < 0) return;
        string s = grid.Rows[row].Cells[1].Value?.ToString() ?? "0";
        bool val = s is "1" or "true" or "TRUE";
        if (coil) _server.Store.SetCoil((ushort)row, val);
        else _server.Store.SetDiscreteInput((ushort)row, val);
    }

    private void StepSimulation()
    {
        _simTick++;
        _server.Store.SetHoldingRegister(0, (ushort)(_simTick % 1000));
        _server.Store.SetHoldingRegister(1, (ushort)(500 + 400 * Math.Sin(_simTick * 0.2)));
        ushort[] f32 = ValueCodec.EncodeFloat32((float)(25.0 + 5.0 * Math.Sin(_simTick * 0.15)), WordOrder.ABCD);
        _server.Store.SetHoldingRegister(2, f32[0]);
        _server.Store.SetHoldingRegister(3, f32[1]);
    }

    private void ImportMbs()
    {
        using var ofd = new OpenFileDialog { Filter = "DBI Modbus Slave|*.mbs|All files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var doc = WorkspaceService.LoadMbs(ofd.FileName);
            _server.Store.LoadMbs(doc);
            SyncGridsFromStore();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ExportMbs()
    {
        using var sfd = new SaveFileDialog { Filter = "DBI Modbus Slave|*.mbs", FileName = "slave-data.mbs" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var block = new PollBlock { Name = "Slave", StartAddress = 0, Quantity = 100, Function = ModbusFunction.ReadHoldingRegisters };
        var snap = new BlockSnapshot { Registers = _server.Store.HoldingRegisters[..100], Quality = DataQuality.Good };
        WorkspaceService.ExportMbs(sfd.FileName, block, snap);
    }
}
