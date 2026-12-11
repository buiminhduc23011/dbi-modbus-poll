using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class ReadWriteDefinitionDialog : Form
{
    private readonly TextBox _txtName = new();
    private readonly NumericUpDown _numSlaveId = new() { Minimum = 0, Maximum = 255, Value = 1 };
    private readonly ComboBox _cmbFunction = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtAddress = new() { Text = "0" };
    private readonly Label _lblAddressPreview = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly NumericUpDown _numQuantity = new() { Minimum = 1, Maximum = 2000, Value = 10 };
    private readonly NumericUpDown _numScanRate = new() { Minimum = 0, Maximum = 3600000, Value = 1000 };
    private readonly NumericUpDown _numRows = new() { Minimum = 1, Maximum = 2000, Value = 10 };

    private readonly CheckBox _chkDisabled = new() { AutoSize = true, Text = "Read/Write Disabled" };
    private readonly CheckBox _chkDisableOnError = new() { AutoSize = true, Text = "Disable on Error" };
    private readonly CheckBox _chkHideNames = new() { AutoSize = true, Text = "Hide Name Columns" };
    private readonly CheckBox _chkAddrInCell = new() { AutoSize = true, Text = "Address in Cell" };
    private readonly CheckBox _chkPlcBase1 = new() { AutoSize = true, Text = "PLC Addresses (Base 1)" };
    private readonly CheckBox _chkSixDigit = new() { AutoSize = true, Text = "6-Digit Addresses" };
    private readonly CheckBox _chkEnron = new() { AutoSize = true, Text = "Enron/Daniel Mode" };

    public PollBlock ResultBlock { get; }

    public ReadWriteDefinitionDialog(PollBlock block)
    {
        ContextHelp.Attach(this);
        ResultBlock = block.Clone();
        Text = "Read/Write Definition (F8)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 440);

        BuildLayout();
        LoadFromBlock(ResultBlock);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _cmbFunction.Items.AddRange([
            ModbusFunction.ReadCoils,
            ModbusFunction.ReadDiscreteInputs,
            ModbusFunction.ReadHoldingRegisters,
            ModbusFunction.ReadInputRegisters
        ]);
        _cmbFunction.SelectedIndexChanged += (_, _) => UpdateLimitsAndPreview();
        _txtAddress.TextChanged += (_, _) => UpdateLimitsAndPreview();
        _chkPlcBase1.CheckedChanged += (_, _) => UpdateLimitsAndPreview();
        _chkSixDigit.CheckedChanged += (_, _) => UpdateLimitsAndPreview();

        _txtName.Dock = DockStyle.Fill;
        _numSlaveId.Dock = DockStyle.Fill;
        _cmbFunction.Dock = DockStyle.Fill;
        _txtAddress.Dock = DockStyle.Fill;
        _numQuantity.Dock = DockStyle.Fill;
        _numScanRate.Dock = DockStyle.Fill;
        _numRows.Dock = DockStyle.Fill;

        int row = 0;
        AddRow(root, row++, "Window Name:", _txtName);
        AddRow(root, row++, "Slave ID (0=Bcast):", _numSlaveId);
        AddRow(root, row++, "Function:", _cmbFunction);
        AddRow(root, row++, "Address:", _txtAddress);
        root.Controls.Add(_lblAddressPreview, 1, row++);
        AddRow(root, row++, "Quantity:", _numQuantity);
        AddRow(root, row++, "Scan Rate (ms):", _numScanRate);
        AddRow(root, row++, "Rows:", _numRows);

        var checks = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        checks.Controls.Add(_chkDisabled, 0, 0);
        checks.Controls.Add(_chkDisableOnError, 1, 0);
        checks.Controls.Add(_chkHideNames, 0, 1);
        checks.Controls.Add(_chkAddrInCell, 1, 1);
        checks.Controls.Add(_chkPlcBase1, 0, 2);
        checks.Controls.Add(_chkSixDigit, 1, 2);
        checks.Controls.Add(_chkEnron, 0, 3);
        root.Controls.Add(checks, 0, row);
        root.SetColumnSpan(checks, 2);
        row++;

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 10, 0, 0) };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 85 };
        var btnOk = new Button { Text = "OK", Width = 85 };
        btnOk.Click += OnOkClick;
        btns.Controls.AddRange([btnCancel, btnOk]);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
        DialogLayout.Attach(this, root, btns);
    }

    private static void AddRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        panel.Controls.Add(control, 1, row);
    }

    private void LoadFromBlock(PollBlock b)
    {
        _txtName.Text = b.Name;
        _numSlaveId.Value = b.SlaveId;
        _cmbFunction.SelectedItem = b.Function;
        _chkPlcBase1.Checked = b.PlcAddressesBase1;
        _chkSixDigit.Checked = b.SixDigitAddresses;
        _txtAddress.Text = b.PlcAddressesBase1 || b.SixDigitAddresses
            ? ModbusAddress.Format(b.Function, b.StartAddress, b.PlcAddressesBase1, b.SixDigitAddresses)
            : b.StartAddress.ToString();
        _numQuantity.Value = Math.Clamp(b.Quantity, 1, ModbusAddress.GetMaxQuantity(b.Function));
        _numScanRate.Value = Math.Clamp(b.ScanRateMs, 0, 3600000);
        _numRows.Value = Math.Clamp(b.Rows, 1, 2000);
        _chkDisabled.Checked = b.Disabled;
        _chkDisableOnError.Checked = b.DisableOnError;
        _chkHideNames.Checked = b.HideNameColumns;
        _chkAddrInCell.Checked = b.AddressInCell;
        _chkEnron.Checked = b.EnronMode;
        UpdateLimitsAndPreview();
    }

    private void UpdateLimitsAndPreview()
    {
        var fn = (ModbusFunction)(_cmbFunction.SelectedItem ?? ModbusFunction.ReadHoldingRegisters);
        int max = ModbusAddress.GetMaxQuantity(fn);
        _numQuantity.Maximum = max;
        if (_numQuantity.Value > max) _numQuantity.Value = max;

        try
        {
            ushort proto = ModbusAddress.Parse(_txtAddress.Text, fn, _chkPlcBase1.Checked, _chkSixDigit.Checked);
            string plc = ModbusAddress.Format(fn, proto, true, _chkSixDigit.Checked);
            _lblAddressPreview.ForeColor = Color.DimGray;
            _lblAddressPreview.Text = $"Protocol: {proto} (0x{proto:X4})  |  PLC: {plc}";
        }
        catch (Exception ex)
        {
            _lblAddressPreview.ForeColor = Color.Crimson;
            _lblAddressPreview.Text = ex.Message;
        }
    }

    private void OnOkClick(object? sender, EventArgs e)
    {
        var fn = (ModbusFunction)(_cmbFunction.SelectedItem ?? ModbusFunction.ReadHoldingRegisters);
        try
        {
            ushort proto = ModbusAddress.Parse(_txtAddress.Text, fn, _chkPlcBase1.Checked, _chkSixDigit.Checked);
            ushort qty = (ushort)_numQuantity.Value;
            ModbusAddress.ValidateRange(fn, proto, qty);

            ResultBlock.Name = string.IsNullOrWhiteSpace(_txtName.Text) ? "Mbpoll" : _txtName.Text.Trim();
            ResultBlock.SlaveId = (byte)_numSlaveId.Value;
            ResultBlock.Function = fn;
            ResultBlock.StartAddress = proto;
            ResultBlock.Quantity = qty;
            ResultBlock.ScanRateMs = (int)_numScanRate.Value;
            ResultBlock.Rows = (int)_numRows.Value;
            ResultBlock.Disabled = _chkDisabled.Checked;
            ResultBlock.DisableOnError = _chkDisableOnError.Checked;
            ResultBlock.HideNameColumns = _chkHideNames.Checked;
            ResultBlock.AddressInCell = _chkAddrInCell.Checked;
            ResultBlock.PlcAddressesBase1 = _chkPlcBase1.Checked;
            ResultBlock.SixDigitAddresses = _chkSixDigit.Checked;
            ResultBlock.EnronMode = _chkEnron.Checked;

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid Definition", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
