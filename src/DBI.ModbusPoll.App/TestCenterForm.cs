using System.Text;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class TestCenterForm : Form
{
    private readonly Func<ModbusSession?> _sessionProvider;
    private readonly TextBox _txtInput = new() { Multiline = true, Height = 64, Dock = DockStyle.Fill, Font = new Font("Consolas", 10f), Text = "01 03 00 00 00 0A // Read 10 HR" };
    private readonly ListBox _lstCommands = new() { Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f) };
    private readonly TextBox _txtOutput = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f) };
    private readonly CheckBox _chkAddCrc = new() { Text = "Add CRC16 (RTU)", AutoSize = true };
    private readonly CheckBox _chkAsciiLrc = new() { Text = "Format ASCII + LRC + CRLF", AutoSize = true };
    private readonly CheckBox _chkSendAsPdu = new() { Text = "Send as PDU (auto-wrap MBAP/Unit)", Checked = true, AutoSize = true };

    public TestCenterForm(Func<ModbusSession?> sessionProvider)
    {
        ContextHelp.Attach(this);
        _sessionProvider = sessionProvider;
        Text = "Test Center (Alt+T)";
        Size = new Size(760, 520);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));

        root.Controls.Add(_txtInput, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var btnSend = new Button { Text = "Send", Width = 80 };
        var btnAddList = new Button { Text = "Add to List", AutoSize = true };
        var btnOpen = new Button { Text = "Open List...", AutoSize = true };
        var btnSave = new Button { Text = "Save List...", AutoSize = true };
        var btnClear = new Button { Text = "Clear Output", AutoSize = true };
        var btnCopy = new Button { Text = "Copy Output", AutoSize = true };

        btnSend.Click += async (_, _) => await SendAsync();
        btnAddList.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(_txtInput.Text)) _lstCommands.Items.Add(_txtInput.Text.Trim()); };
        _lstCommands.DoubleClick += (_, _) => { if (_lstCommands.SelectedItem is string s) _txtInput.Text = s; };
        btnOpen.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Test Center List|*.txt|All files|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _lstCommands.Items.Clear();
                foreach (string line in File.ReadAllLines(ofd.FileName))
                    if (!string.IsNullOrWhiteSpace(line)) _lstCommands.Items.Add(line);
            }
        };
        btnSave.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog { Filter = "Test Center List|*.txt", FileName = "test-center.txt" };
            if (sfd.ShowDialog(this) == DialogResult.OK)
                File.WriteAllLines(sfd.FileName, _lstCommands.Items.Cast<string>(), Encoding.UTF8);
        };
        btnClear.Click += (_, _) => _txtOutput.Clear();
        btnCopy.Click += (_, _) => { if (_txtOutput.TextLength > 0) Clipboard.SetText(_txtOutput.Text); };

        bar.Controls.AddRange([btnSend, _chkSendAsPdu, _chkAddCrc, _chkAsciiLrc, btnAddList, btnOpen, btnSave, btnClear, btnCopy]);
        root.Controls.Add(bar, 0, 1);
        root.Controls.Add(_lstCommands, 0, 2);
        root.Controls.Add(_txtOutput, 0, 3);
        Controls.Add(root);
    }

    private async Task SendAsync()
    {
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            AppendLine("ERR: Not connected.");
            return;
        }

        try
        {
            byte[] raw = ModbusCrcAndLrc.ParseHexBytes(_txtInput.Text);
            if (raw.Length < 2) throw new FormatException("Enter at least 2 hex bytes (Unit ID + Function Code).");

            if (_chkSendAsPdu.Checked)
            {
                byte unit = raw[0];
                byte[] pdu = raw[1..];
                AppendLine($"Tx PDU (Unit {unit}): {ModbusCrcAndLrc.FormatHexBytes(pdu)}");
                byte[] resp = await session.TransactPduAsync(unit, pdu, expectResponse: unit != 0);
                if (unit == 0) AppendLine("Broadcast sent (unconfirmed)");
                else AppendLine($"Rx PDU: {ModbusCrcAndLrc.FormatHexBytes(resp)}");
            }
            else
            {
                byte[] adu = raw;
                if (_chkAddCrc.Checked) adu = ModbusCrcAndLrc.AppendCrc16(raw);
                else if (_chkAsciiLrc.Checked) adu = Encoding.ASCII.GetBytes(ModbusCrcAndLrc.BuildAsciiFrame(raw));
                AppendLine($"Tx ADU: {ModbusCrcAndLrc.FormatHexBytes(adu)}");
                byte unit = session.Profile?.Transport switch
                {
                    ModbusTransportType.SerialAscii or ModbusTransportType.AsciiOverTcp or ModbusTransportType.AsciiOverUdp =>
                        ModbusCrcAndLrc.ParseAsciiFrame(Encoding.ASCII.GetString(adu))[0],
                    ModbusTransportType.SerialRtu or ModbusTransportType.RtuOverTcp or ModbusTransportType.RtuOverUdp => adu[0],
                    _ => adu.Length >= 8 ? adu[6] : throw new FormatException("Incomplete MBAP header.")
                };
                byte[] resp = await session.TransactRawAsync(adu, expectResponse: unit != 0);
                if (unit == 0) AppendLine("Broadcast sent (unconfirmed)");
                else AppendLine($"Rx ADU: {ModbusCrcAndLrc.FormatHexBytes(resp)}");
            }
        }
        catch (Exception ex)
        {
            AppendLine($"ERR: {ex.Message}");
        }
    }

    private void AppendLine(string text)
    {
        _txtOutput.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {text}{Environment.NewLine}");
    }
}
