using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class WriteDialog : Form
{
    private readonly ModbusSession _session;
    private readonly WriteSafetyService _safety;
    private readonly CancellationTokenSource _closed = new();
    private readonly CellConfig? _cell;
    private readonly bool _isBit;
    private readonly DisplayFormat _format;

    private readonly NumericUpDown _numSlaveId = new() { Minimum = 0, Maximum = 255 };
    private readonly NumericUpDown _numAddress = new() { Minimum = 0, Maximum = 65535 };
    private readonly ComboBox _cmbFunction = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtValue = new();
    private readonly CheckBox _chkCloseOnOk = new() { Text = "Close dialog on Response OK", Checked = true, AutoSize = true };
    private readonly Label _lblStatus = new() { AutoSize = true, ForeColor = Color.Navy };
    private readonly string _oldValueText;
    private readonly PollBlock? _selection;
    private readonly int[]? _offsets;

    public WriteDialog(
        ModbusSession session,
        WriteSafetyService safety,
        byte slaveId,
        ushort address,
        bool isBit,
        DisplayFormat format,
        string currentValue,
        CellConfig? cell = null,
        string? initialTypedChar = null,
        PollBlock? selection = null, int[]? offsets = null)
    {
        ContextHelp.Attach(this);
        _selection = selection;
        _offsets = offsets;
        _session = session;
        _safety = safety;
        FormClosed += (_, _) => { _closed.Cancel(); _closed.Dispose(); };
        _cell = cell;
        _isBit = isBit;
        _format = format;
        _oldValueText = currentValue;

        Text = isBit ? "Write Single / Multiple Coils" : "Write Single / Multiple Registers";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(430, 290);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _numSlaveId.Value = slaveId;
        _numAddress.Value = address;
        _numSlaveId.Dock = DockStyle.Fill;
        _numAddress.Dock = DockStyle.Fill;
        _cmbFunction.Dock = DockStyle.Fill;
        _txtValue.Dock = DockStyle.Fill;
        _txtValue.Text = initialTypedChar ?? currentValue;

        if (isBit)
        {
            _cmbFunction.Items.AddRange([ModbusFunction.WriteSingleCoil, ModbusFunction.WriteMultipleCoils]);
            _cmbFunction.SelectedItem = ModbusFunction.WriteSingleCoil;
        }
        else
        {
            _cmbFunction.Items.AddRange([ModbusFunction.WriteSingleRegister, ModbusFunction.WriteMultipleRegisters]);
            _cmbFunction.SelectedItem = format.RegisterWidth() > 1 ? ModbusFunction.WriteMultipleRegisters : ModbusFunction.WriteSingleRegister;
        }

        if (selection is not null)
        {
            ClientSize = new Size(520, 440);
            _numAddress.Enabled = _numSlaveId.Enabled = _cmbFunction.Enabled = false;
            _cmbFunction.SelectedItem = isBit ? ModbusFunction.WriteMultipleCoils : ModbusFunction.WriteMultipleRegisters;
            _txtValue.Multiline = true;
            _txtValue.ScrollBars = ScrollBars.Vertical;
            _txtValue.Height = 100;
        }
        root.Controls.Add(new Label { Text = "Slave ID (0=Bcast):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        root.Controls.Add(_numSlaveId, 1, 0);
        root.Controls.Add(new Label { Text = "Address (Base 0):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        root.Controls.Add(_numAddress, 1, 1);
        root.Controls.Add(new Label { Text = "Function:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        root.Controls.Add(_cmbFunction, 1, 2);
        root.Controls.Add(new Label { Text = "Current Value:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        root.Controls.Add(new TextBox { Text = currentValue, ReadOnly = true, Multiline = selection is not null, Height = selection is null ? 24 : 78, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical }, 1, 3);
        root.Controls.Add(new Label { Text = isBit ? "Value (0/1, comma):" : $"Value ({format}):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        root.Controls.Add(_txtValue, 1, 4);

        root.Controls.Add(_chkCloseOnOk, 1, 5);
        root.Controls.Add(_lblStatus, 0, 6);
        root.SetColumnSpan(_lblStatus, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 85 };
        var btnSend = new Button { Text = "Send", Width = 85 };
        btnSend.Click += async (_, _) =>
        {
            btnSend.Enabled = false;
            try { await SendAsync(); }
            finally { if (!IsDisposed) btnSend.Enabled = true; }
        };
        btns.Controls.AddRange([btnCancel, btnSend]);
        root.Controls.Add(btns, 0, 7);
        root.SetColumnSpan(btns, 2);

        AcceptButton = btnSend;
        CancelButton = btnCancel;
        Controls.Add(root);
    }

    private async Task SendAsync()
    {
        byte slave = (byte)_numSlaveId.Value;
        ushort addr = (ushort)_numAddress.Value;
        var fn = (ModbusFunction)_cmbFunction.SelectedItem!;
        string input = _txtValue.Text.Trim();

        if (slave == 0)
        {
            var confirm = MessageBox.Show(this,
                "Slave ID 0 is BROADCAST (all slaves will receive the write with no response). Continue?",
                "Broadcast Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }

        _lblStatus.ForeColor = Color.Navy;
        _lblStatus.Text = "Sending...";
        bool? readBackOk = null;

        try
        {
            if (_selection is not null && _offsets is not null)
            {
                var values = input.Replace("\r", "").Split(['\n', '\t']);
                var plan = WritePlanner.Build(_selection, _offsets, values, _safety);
                if (_isBit) await _session.WriteMultipleCoilsAsync(slave, plan.Address, plan.Coils, _closed.Token);
                else
                {
                    await _session.WriteMultipleRegistersAsync(slave, plan.Address, plan.Registers, _closed.Token);
                    readBackOk = await _safety.VerifyReadBackRegistersAsync(_session, slave, plan.Address, plan.Registers);
                }
            }
            else if (_isBit)
            {
                bool[] vals = input.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.ToUpperInvariant() switch
                    {
                        "1" or "TRUE" or "ON" => true,
                        "0" or "FALSE" or "OFF" => false,
                        _ => throw new FormatException($"Invalid coil value '{s}'.")
                    }).ToArray();
                if (vals.Length == 0) throw new FormatException("Enter 0/1 or true/false.");
                _safety.ValidateBeforeWrite(_cell, vals[0] ? 1 : 0);

                if (fn == ModbusFunction.WriteSingleCoil && vals.Length == 1)
                    await _session.WriteSingleCoilAsync(slave, addr, vals[0], _closed.Token);
                else
                    await _session.WriteMultipleCoilsAsync(slave, addr, vals, _closed.Token);
            }
            else
            {
                ushort[] regs;
                if (input.Contains(',') || input.Contains(';'))
                {
                    regs = input.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
                        .SelectMany(part => ValueCodec.ParseAndEncode(part.Trim(), _format, _cell?.Scaling))
                        .ToArray();
                }
                else
                {
                    if (double.TryParse(input, System.Globalization.CultureInfo.InvariantCulture, out double num))
                        _safety.ValidateBeforeWrite(_cell, num);
                    else
                        _safety.ValidateBeforeWrite(_cell, null);
                    regs = ValueCodec.ParseAndEncode(input, _format, _cell?.Scaling);
                }

                if (fn == ModbusFunction.WriteSingleRegister && regs.Length == 1)
                    await _session.WriteSingleRegisterAsync(slave, addr, regs[0], _closed.Token);
                else
                    await _session.WriteMultipleRegistersAsync(slave, addr, regs, _closed.Token);

                if (slave != 0) readBackOk = await _safety.VerifyReadBackRegistersAsync(_session, slave, addr, regs);
            }

            _safety.RecordAudit(new WriteAuditEvent(
                DateTimeOffset.UtcNow, Environment.UserName, _session.Profile?.Summary ?? "Active",
                slave, fn, addr, _oldValueText, input, true, readBackOk, null));

            _lblStatus.ForeColor = Color.DarkGreen;
            _lblStatus.Text = slave == 0 ? "Broadcast sent (unconfirmed)" : readBackOk == false ? "Response OK (Read-back mismatch!)" : "Response OK";
            if (_chkCloseOnOk.Checked)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (Exception ex)
        {
            _safety.RecordAudit(new WriteAuditEvent(
                DateTimeOffset.UtcNow, Environment.UserName, _session.Profile?.Summary ?? "Active",
                slave, fn, addr, _oldValueText, input, false, null, ex.Message));
            _lblStatus.ForeColor = Color.Crimson;
            _lblStatus.Text = $"Error: {ex.Message}";
        }
    }
}
