using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class LogSetupDialog : Form
{
    private readonly TextBox _txtPath = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _cmbDelimiter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _numInterval = new() { Minimum = 0, Maximum = 86400, Value = 0, Dock = DockStyle.Fill };
    private readonly CheckBox _chkOnChange = new() { Text = "Log on Value Change Only", AutoSize = true };
    private readonly CheckBox _chkErrors = new() { Text = "Log Errors", Checked = true, AutoSize = true };
    private readonly CheckBox _chkDate = new() { Text = "Include Date", Checked = true, AutoSize = true };
    private readonly CheckBox _chkMs = new() { Text = "Include Milliseconds", Checked = true, AutoSize = true };
    private readonly CheckBox _chkHeader = new() { Text = "Include Header", Checked = true, AutoSize = true };
    private readonly CheckBox _chkAppend = new() { Text = "Append to Existing File", Checked = true, AutoSize = true };
    private readonly CheckBox _chkFlush = new() { Text = "Auto Flush", Checked = true, AutoSize = true };
    private readonly CheckBox _chkMidnight = new() { Text = "New File at Midnight", AutoSize = true };

    private readonly NumericUpDown _maxRows = new() { Minimum = 10, Maximum = 1_048_576, Dock = DockStyle.Fill };
    public int ExcelMaxRows => (int)_maxRows.Value;
    private readonly CheckBox _address = new() { Text = "Include Address", AutoSize = true, Checked = true };
    public TextLogConfig ResultConfig { get; } = new();

    public LogSetupDialog(bool excelMode = false, TextLogConfig? saved = null, int excelMaxRows = 100_000)
    {
        ContextHelp.Attach(this);
        Text = excelMode ? "Excel Logging Setup (Alt+X)" : "Text Logging Setup (Alt+L)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, excelMode ? 150 : 340);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));

        _txtPath.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            excelMode ? $"modbus-log-{DateTime.Now:yyyyMMdd-HHmm}.xlsx" : $"modbus-log-{DateTime.Now:yyyyMMdd-HHmm}.csv");

        var btnBrowse = new Button { Text = "Browse...", Dock = DockStyle.Fill };
        btnBrowse.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog
            {
                Filter = excelMode ? "Excel Workbook|*.xlsx" : "CSV/Text Log|*.csv;*.txt|All files|*.*",
                FileName = Path.GetFileName(_txtPath.Text)
            };
            if (sfd.ShowDialog(this) == DialogResult.OK) _txtPath.Text = sfd.FileName;
        };

        root.Controls.Add(new Label { Text = "Output File:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        root.Controls.Add(_txtPath, 1, 0);
        root.Controls.Add(btnBrowse, 2, 0);

        int row = 1;
        if (excelMode)
        {
            _maxRows.Value = Math.Clamp(excelMaxRows, 10, 1_048_576);
            root.Controls.Add(new Label { Text = "Rows per sheet" }, 0, row);
            root.Controls.Add(_maxRows, 1, row++);
        }
        if (!excelMode)
        {
            _cmbDelimiter.Items.AddRange(Enum.GetValues<LogDelimiter>().Cast<object>().ToArray());
            _cmbDelimiter.SelectedItem = LogDelimiter.Comma;
            root.Controls.Add(new Label { Text = "Delimiter:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            root.Controls.Add(_cmbDelimiter, 1, row);
            root.SetColumnSpan(_cmbDelimiter, 2);
            row++;

            root.Controls.Add(new Label { Text = "Interval (0=Poll):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            root.Controls.Add(_numInterval, 1, row);
            root.SetColumnSpan(_numInterval, 2);
            row++;

            var checks = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
            checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            checks.Controls.Add(_chkOnChange, 0, 0);
            checks.Controls.Add(_chkErrors, 1, 0);
            checks.Controls.Add(_chkDate, 0, 1);
            checks.Controls.Add(_chkMs, 1, 1);
            checks.Controls.Add(_chkHeader, 0, 2);
            checks.Controls.Add(_chkAppend, 1, 2);
            checks.Controls.Add(_chkFlush, 0, 3);
            checks.Controls.Add(_chkMidnight, 1, 3);
            checks.Controls.Add(_address, 0, 4);
            root.Controls.Add(checks, 0, row);
            root.SetColumnSpan(checks, 3);
            row++;
        }

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        if (saved is not null)
        {
            if (!string.IsNullOrWhiteSpace(saved.FilePath)) _txtPath.Text = saved.FilePath;
            _numInterval.Value = Math.Clamp(saved.IntervalSeconds, 0, 86400);
            _cmbDelimiter.SelectedItem = saved.Delimiter;
            _chkOnChange.Checked = saved.LogOnChangeOnly;
            _chkErrors.Checked = saved.LogErrors;
            _chkDate.Checked = saved.IncludeDate;
            _chkMs.Checked = saved.IncludeMilliseconds;
            _chkHeader.Checked = saved.IncludeHeader;
            _chkAppend.Checked = saved.AppendToFile;
            _chkFlush.Checked = saved.AutoFlush;
            _chkMidnight.Checked = saved.NewFileAtMidnight;
            _address.Checked = saved.IncludeAddress;
        }
        var btnOk = new Button { Text = "Start Log", Width = 85 };
        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_txtPath.Text)) return;
            ResultConfig.FilePath = _txtPath.Text.Trim();
            ResultConfig.Delimiter = (LogDelimiter)(_cmbDelimiter.SelectedItem ?? LogDelimiter.Comma);
            ResultConfig.IntervalSeconds = (int)_numInterval.Value;
            ResultConfig.LogOnChangeOnly = _chkOnChange.Checked;
            ResultConfig.LogErrors = _chkErrors.Checked;
            ResultConfig.IncludeAddress = _address.Checked;
            ResultConfig.IncludeDate = _chkDate.Checked;
            ResultConfig.IncludeMilliseconds = _chkMs.Checked;
            ResultConfig.IncludeHeader = _chkHeader.Checked;
            ResultConfig.AppendToFile = _chkAppend.Checked;
            ResultConfig.AutoFlush = _chkFlush.Checked;
            ResultConfig.NewFileAtMidnight = _chkMidnight.Checked;
            DialogResult = DialogResult.OK;
            Close();
        };
        btns.Controls.AddRange([btnCancel, btnOk]);
        root.Controls.Add(btns, 0, row);
        root.SetColumnSpan(btns, 3);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
        Controls.Add(root);
    }
}

public sealed class DynamicWriteDialog : Form
{
    private readonly Func<ModbusSession?> _sessionProvider;
    private readonly NumericUpDown _numSlave = new() { Minimum = 1, Maximum = 255, Value = 1 };
    private readonly NumericUpDown _numAddress = new() { Minimum = 0, Maximum = 65535, Value = 0 };
    private readonly ComboBox _cmbKind = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _numMin = new() { Minimum = 0, Maximum = 65535, Value = 0 };
    private readonly NumericUpDown _numMax = new() { Minimum = 0, Maximum = 65535, Value = 100 };
    private readonly NumericUpDown _numStep = new() { Minimum = 1, Maximum = 10000, Value = 5 };
    private readonly NumericUpDown _numInterval = new() { Minimum = 100, Maximum = 60000, Value = 1000 };
    private readonly Label _lblStatus = new() { AutoSize = true, Text = "Stopped" };
    private readonly System.Windows.Forms.Timer _timer = new();
    private double _currentValue;
    private double _phase;
    private readonly Random _rng = new();

    public DynamicWriteDialog(Func<ModbusSession?> sessionProvider)
    {
        _sessionProvider = sessionProvider;
        Text = "Dynamic Write Simulation";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(370, 310);

        _cmbKind.Items.AddRange([DynamicSimulationKind.Ramp, DynamicSimulationKind.Sine, DynamicSimulationKind.Random, DynamicSimulationKind.Toggle]);
        _cmbKind.SelectedIndex = 0;

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        Add(t, 0, "Slave ID:", _numSlave);
        Add(t, 1, "Register Addr:", _numAddress);
        Add(t, 2, "Waveform:", _cmbKind);
        Add(t, 3, "Min:", _numMin);
        Add(t, 4, "Max:", _numMax);
        Add(t, 5, "Step:", _numStep);
        Add(t, 6, "Interval (ms):", _numInterval);
        t.Controls.Add(_lblStatus, 0, 7);
        t.SetColumnSpan(_lblStatus, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnStop = new Button { Text = "Stop", Width = 80 };
        var btnStart = new Button { Text = "Start", Width = 80 };
        btnStart.Click += (_, _) =>
        {
            _currentValue = (double)_numMin.Value;
            _phase = 0;
            _timer.Interval = (int)_numInterval.Value;
            _timer.Start();
            _lblStatus.Text = "Running...";
        };
        btnStop.Click += (_, _) => { _timer.Stop(); _lblStatus.Text = "Stopped"; };
        btns.Controls.AddRange([btnStop, btnStart]);
        t.Controls.Add(btns, 0, 8);
        t.SetColumnSpan(btns, 2);

        _timer.Tick += async (_, _) => await StepWriteAsync();
        FormClosing += (_, _) => _timer.Stop();
        Controls.Add(t);
    }

    private async Task StepWriteAsync()
    {
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            _lblStatus.Text = "Waiting for connection...";
            return;
        }

        double min = (double)_numMin.Value;
        double max = Math.Max(min + 1, (double)_numMax.Value);
        double step = (double)_numStep.Value;
        var kind = (DynamicSimulationKind)_cmbKind.SelectedItem!;

        ushort nextVal = kind switch
        {
            DynamicSimulationKind.Ramp => (ushort)(_currentValue = _currentValue + step > max ? min : _currentValue + step),
            DynamicSimulationKind.Sine => (ushort)(min + (max - min) * (0.5 + 0.5 * Math.Sin(_phase += 0.25))),
            DynamicSimulationKind.Random => (ushort)_rng.Next((int)min, (int)max + 1),
            DynamicSimulationKind.Toggle => (ushort)(_currentValue = Math.Abs(_currentValue - min) < 0.5 ? max : min),
            _ => 0
        };

        try
        {
            await session.WriteSingleRegisterAsync((byte)_numSlave.Value, (ushort)_numAddress.Value, nextVal);
            _lblStatus.Text = $"Wrote {nextVal} to HR[{(ushort)_numAddress.Value}] at {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            _lblStatus.Text = $"Write error: {ex.Message}";
        }
    }

    private static void Add(TableLayoutPanel t, int row, string lbl, Control c)
    {
        c.Dock = DockStyle.Fill;
        t.Controls.Add(new Label { Text = lbl, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        t.Controls.Add(c, 1, row);
    }
}
