using System.Globalization;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class ScalingDialog : Form
{
    private readonly CheckBox _chkEnabled = new() { Text = "Enable Linear Scaling", AutoSize = true };
    private readonly TextBox _txtRawMin = new();
    private readonly TextBox _txtRawMax = new();
    private readonly TextBox _txtScaledMin = new();
    private readonly TextBox _txtScaledMax = new();
    private readonly NumericUpDown _numPrecision = new() { Minimum = 0, Maximum = 8, Value = 2 };
    private readonly TextBox _txtUnit = new();

    public ScalingConfig Result { get; }

    public ScalingDialog(ScalingConfig current)
    {
        Result = current.Clone();
        Text = "Scaling (Ctrl+Shift+S)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(390, 320);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _chkEnabled.Checked = Result.Enabled;
        _txtRawMin.Text = Result.RawMin.ToString(CultureInfo.InvariantCulture);
        _txtRawMax.Text = Result.RawMax.ToString(CultureInfo.InvariantCulture);
        _txtScaledMin.Text = Result.ScaledMin.ToString(CultureInfo.InvariantCulture);
        _txtScaledMax.Text = Result.ScaledMax.ToString(CultureInfo.InvariantCulture);
        _numPrecision.Value = Math.Clamp(Result.Precision, 0, 8);
        _txtUnit.Text = Result.Unit;

        t.Controls.Add(_chkEnabled, 0, 0);
        t.SetColumnSpan(_chkEnabled, 2);
        var showRaw = new CheckBox { Text = "Show raw alongside scaled value", AutoSize = true, Checked = Result.ShowRaw };
        t.Controls.Add(showRaw, 0, 7);
        t.SetColumnSpan(showRaw, 2);
        Add(t, 1, "Raw Min (X1):", _txtRawMin);
        Add(t, 2, "Raw Max (X2):", _txtRawMax);
        Add(t, 3, "Scaled Min (Y1):", _txtScaledMin);
        Add(t, 4, "Scaled Max (Y2):", _txtScaledMax);
        Add(t, 5, "Decimals:", _numPrecision);
        Add(t, 6, "Unit:", _txtUnit);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", Width = 80 };
        btnOk.Click += (_, _) =>
        {
            if (!double.TryParse(_txtRawMin.Text, CultureInfo.InvariantCulture, out double r1) ||
                !double.TryParse(_txtRawMax.Text, CultureInfo.InvariantCulture, out double r2) ||
                !double.TryParse(_txtScaledMin.Text, CultureInfo.InvariantCulture, out double s1) ||
                !double.TryParse(_txtScaledMax.Text, CultureInfo.InvariantCulture, out double s2) ||
                r1 == r2)
            {
                MessageBox.Show(this, "Invalid scaling numbers (Raw Min must differ from Raw Max).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Result.Enabled = _chkEnabled.Checked;
            Result.ShowRaw = showRaw.Checked;
            Result.RawMin = r1;
            Result.RawMax = r2;
            Result.ScaledMin = s1;
            Result.ScaledMax = s2;
            Result.Precision = (int)_numPrecision.Value;
            Result.Unit = _txtUnit.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };
        btns.Controls.AddRange([btnCancel, btnOk]);
        t.Controls.Add(btns, 0, 8);
        t.SetColumnSpan(btns, 2);
        AcceptButton = btnOk;
        CancelButton = btnCancel;
        Controls.Add(t);
    }

    private static void Add(TableLayoutPanel t, int row, string lbl, Control ctrl)
    {
        ctrl.Dock = DockStyle.Fill;
        t.Controls.Add(new Label { Text = lbl, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        t.Controls.Add(ctrl, 1, row);
    }
}

public sealed class ConditionalColorsDialog : Form
{
    private readonly CheckBox _chkEnabled = new() { Text = "Enable Conditional Colors", AutoSize = true };
    private readonly ComboBox _cmbOp1 = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtVal1 = new();
    private readonly Button _btnBg1 = new() { Text = "Rule 1 Bg", Width = 80 };
    private readonly ComboBox _cmbOp2 = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtVal2 = new();
    private readonly Button _btnBg2 = new() { Text = "Rule 2 Bg", Width = 80 };

    public ConditionalColorsConfig Result { get; }

    public ConditionalColorsDialog(ConditionalColorsConfig current)
    {
        Result = current.Clone();
        Text = "Conditional Colors (Alt+Shift+C)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(590, 260);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 4 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));

        var ops = Enum.GetValues<ColorConditionOperator>().Cast<object>().ToArray();
        _cmbOp1.Items.AddRange(ops);
        _cmbOp2.Items.AddRange(ops);

        _chkEnabled.Checked = Result.Enabled;
        _cmbOp1.SelectedItem = Result.Rule1.Operator;
        _txtVal1.Text = Result.Rule1.Threshold.ToString(CultureInfo.InvariantCulture);
        _btnBg1.BackColor = ColorTranslator.FromHtml(Result.Rule1.BackgroundHex);
        _cmbOp2.SelectedItem = Result.Rule2.Operator;
        _txtVal2.Text = Result.Rule2.Threshold.ToString(CultureInfo.InvariantCulture);
        _btnBg2.BackColor = ColorTranslator.FromHtml(Result.Rule2.BackgroundHex);

        _btnBg1.Click += (_, _) => PickColor(_btnBg1, hex => Result.Rule1.BackgroundHex = hex);
        _btnBg2.Click += (_, _) => PickColor(_btnBg2, hex => Result.Rule2.BackgroundHex = hex);

        t.ColumnCount = 5;
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        Button ColorButton(string label, string hex, Action<string> setter)
        {
            var button = new Button { Text = label, BackColor = ColorTranslator.FromHtml(hex), Dock = DockStyle.Fill };
            button.Click += (_, _) => PickColor(button, setter);
            return button;
        }
        t.Controls.Add(ColorButton("Text", Result.Rule1.ForegroundHex, v => Result.Rule1.ForegroundHex = v), 4, 1);
        t.Controls.Add(ColorButton("Text", Result.Rule2.ForegroundHex, v => Result.Rule2.ForegroundHex = v), 4, 2);
        t.Controls.Add(new Label { Text = "Normal" }, 0, 3);
        t.Controls.Add(ColorButton("Background", Result.NormalBackgroundHex, v => Result.NormalBackgroundHex = v), 3, 3);
        t.Controls.Add(ColorButton("Text", Result.NormalForegroundHex, v => Result.NormalForegroundHex = v), 4, 3);
        t.Controls.Add(_chkEnabled, 0, 0);
        t.SetColumnSpan(_chkEnabled, 4);

        t.Controls.Add(new Label { Text = "Rule 1:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        t.Controls.Add(_cmbOp1, 1, 1);
        t.Controls.Add(_txtVal1, 2, 1);
        t.Controls.Add(_btnBg1, 3, 1);

        t.Controls.Add(new Label { Text = "Rule 2:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        t.Controls.Add(_cmbOp2, 1, 2);
        t.Controls.Add(_txtVal2, 2, 2);
        t.Controls.Add(_btnBg2, 3, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", Width = 80 };
        btnOk.Click += (_, _) =>
        {
            Result.Enabled = _chkEnabled.Checked;
            Result.Rule1.Operator = (ColorConditionOperator)(_cmbOp1.SelectedItem ?? ColorConditionOperator.None);
            double.TryParse(_txtVal1.Text, CultureInfo.InvariantCulture, out double v1);
            Result.Rule1.Threshold = v1;
            Result.Rule2.Operator = (ColorConditionOperator)(_cmbOp2.SelectedItem ?? ColorConditionOperator.None);
            double.TryParse(_txtVal2.Text, CultureInfo.InvariantCulture, out double v2);
            Result.Rule2.Threshold = v2;
            DialogResult = DialogResult.OK;
            Close();
        };
        btns.Controls.AddRange([btnCancel, btnOk]);
        t.Controls.Add(btns, 0, 4);
        t.SetColumnSpan(btns, 5);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
        Controls.Add(t);
    }

    private void PickColor(Button btn, Action<string> setter)
    {
        using var dlg = new ColorDialog { Color = btn.BackColor };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            btn.BackColor = dlg.Color;
            setter(ColorTranslator.ToHtml(dlg.Color));
        }
    }
}

public sealed class ValueNamesDialog : Form
{
    private readonly CheckBox _chkEnabled = new() { Text = "Enable Value Names (key=label per line)", AutoSize = true };
    private readonly TextBox _txtMap = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f) };

    public ValueNamesConfig Result { get; private set; }

    public ValueNamesDialog(ValueNamesConfig current)
    {
        Result = current.Clone();
        Text = "Value Names (Ctrl+Shift+V)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(400, 320);

        _chkEnabled.Checked = Result.Enabled;
        _txtMap.Text = Result.ToText();

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(_chkEnabled, 0, 0);
        root.Controls.Add(_txtMap, 0, 1);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", Width = 80 };
        var btnImport = new Button { Text = "Import...", Width = 80 };
        btnImport.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Text files|*.txt|All files|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                _txtMap.Text = File.ReadAllText(ofd.FileName);
        };
        btnOk.Click += (_, _) =>
        {
            Result = ValueNamesConfig.ParseText(_txtMap.Text, _chkEnabled.Checked);
            DialogResult = DialogResult.OK;
            Close();
        };
        var export = new Button { Text = "Export...", Width = 80 };
        export.Click += (_, _) =>
        {
            using var save = new SaveFileDialog { Filter = "Text files|*.txt", DefaultExt = "txt" };
            if (save.ShowDialog(this) == DialogResult.OK) File.WriteAllText(save.FileName, _txtMap.Text);
        };
        btns.Controls.AddRange([btnCancel, btnOk, btnImport, export]);
        root.Controls.Add(btns, 0, 2);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
        Controls.Add(root);
    }
}

public sealed class WriteSafetyDialog : Form
{
    public WriteSafetyDialog(WriteSafetyPolicy policy)
    {
        Text = "DBI Write Safety & Audit Policy";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 230);

        var chkRequire = new CheckBox { Text = "Require Write-Enable mode (block writes when locked)", Checked = policy.RequireWriteEnable, AutoSize = true };
        var chkEnabled = new CheckBox { Text = "Write Mode Currently ENABLED", Checked = policy.WriteEnabled, AutoSize = true };
        var chkMinMax = new CheckBox { Text = "Enforce Profile Min/Max Range Limits", Checked = policy.EnforceMinMax, AutoSize = true };
        var chkReadBack = new CheckBox { Text = "Verify Read-Back After Register Write", Checked = policy.VerifyReadBack, AutoSize = true };
        var chkAudit = new CheckBox { Text = "Record Write Audit Log (JSONL)", Checked = policy.EnableAuditLog, AutoSize = true };

        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12), WrapContents = false };
        root.Controls.AddRange([chkRequire, chkEnabled, chkMinMax, chkReadBack, chkAudit]);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 42, Padding = new Padding(8) };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", Width = 80 };
        btnOk.Click += (_, _) =>
        {
            policy.RequireWriteEnable = chkRequire.Checked;
            policy.WriteEnabled = chkEnabled.Checked;
            policy.EnforceMinMax = chkMinMax.Checked;
            policy.VerifyReadBack = chkReadBack.Checked;
            policy.EnableAuditLog = chkAudit.Checked;
            DialogResult = DialogResult.OK;
            Close();
        };
        btns.Controls.AddRange([btnCancel, btnOk]);
        Controls.Add(root);
        Controls.Add(btns);
        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }
}
