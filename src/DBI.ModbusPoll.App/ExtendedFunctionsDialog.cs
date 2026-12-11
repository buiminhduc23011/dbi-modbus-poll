using System.Globalization;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class ExtendedFunctionsDialog : Form
{
    private readonly Func<ModbusSession?> _sessionProvider;
    private readonly NumericUpDown _numSlave = new() { Minimum = 1, Maximum = 255, Value = 1, Width = 70 };
    private readonly ComboBox _cmbFunc = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly TextBox _txtParam1 = new() { Width = 140, Text = "0" };
    private readonly TextBox _txtParam2 = new() { Width = 140, Text = "65535" };
    private readonly TextBox _txtParam3 = new() { Width = 140, Text = "0" };
    private readonly Label _lblParam1 = new() { AutoSize = true };
    private readonly Label _lblParam2 = new() { AutoSize = true };
    private readonly Label _lblParam3 = new() { AutoSize = true };
    private readonly TextBox _txtOutput = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f) };

    public ExtendedFunctionsDialog(Func<ModbusSession?> sessionProvider)
    {
        _sessionProvider = sessionProvider;
        Text = "Extended Modbus Functions (FC08 / FC11 / FC17 / FC22 / FC23 / FC43-14)";
        Size = new Size(640, 440);
        StartPosition = FormStartPosition.CenterParent;

        _cmbFunc.Items.AddRange([
            "FC08 - Diagnostics (Sub-function + Data)",
            "FC11 - Get Comm Event Counter",
            "FC17 - Report Server ID",
            "FC22 - Mask Write Register (Addr, AND, OR)",
            "FC23 - Read/Write Multiple Registers",
            "FC43/14 - Read Device Identification"
        ]);
        _cmbFunc.SelectedIndex = 5;
        _cmbFunc.SelectedIndexChanged += (_, _) => UpdateLabels();

        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10), ColumnCount = 4 };
        top.Controls.Add(new Label { Text = "Slave ID:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        top.Controls.Add(_numSlave, 1, 0);
        top.Controls.Add(new Label { Text = "Function:", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
        top.Controls.Add(_cmbFunc, 3, 0);

        top.Controls.Add(_lblParam1, 0, 1);
        top.Controls.Add(_txtParam1, 1, 1);
        top.Controls.Add(_lblParam2, 2, 1);
        top.Controls.Add(_txtParam2, 3, 1);

        top.Controls.Add(_lblParam3, 0, 2);
        top.Controls.Add(_txtParam3, 1, 2);
        var btnExec = new Button { Text = "Execute", Width = 100 };
        btnExec.Click += async (_, _) => await ExecuteAsync();
        top.Controls.Add(btnExec, 3, 2);

        Controls.Add(_txtOutput);
        Controls.Add(top);
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        switch (_cmbFunc.SelectedIndex)
        {
            case 0: // FC08
                _lblParam1.Text = "Sub-Func (hex/dec):"; _txtParam1.Text = "0";
                _lblParam2.Text = "Data (0-65535):"; _txtParam2.Text = "4660";
                _lblParam3.Text = "(Unused):"; _txtParam3.Text = "";
                break;
            case 1: // FC11
            case 2: // FC17
                _lblParam1.Text = "(No params):"; _txtParam1.Text = "";
                _lblParam2.Text = ""; _txtParam2.Text = "";
                _lblParam3.Text = ""; _txtParam3.Text = "";
                break;
            case 3: // FC22
                _lblParam1.Text = "Address:"; _txtParam1.Text = "0";
                _lblParam2.Text = "AND Mask (hex):"; _txtParam2.Text = "0x00FF";
                _lblParam3.Text = "OR Mask (hex):"; _txtParam3.Text = "0x0010";
                break;
            case 4: // FC23
                _lblParam1.Text = "Read Addr,Qty:"; _txtParam1.Text = "0,5";
                _lblParam2.Text = "Write Addr:"; _txtParam2.Text = "0";
                _lblParam3.Text = "Write Values:"; _txtParam3.Text = "10,20,30";
                break;
            default: // FC43/14
                _lblParam1.Text = "ReadDevIdCode (1-4):"; _txtParam1.Text = "1";
                _lblParam2.Text = "Object ID (0-255):"; _txtParam2.Text = "0";
                _lblParam3.Text = ""; _txtParam3.Text = "";
                break;
        }
    }

    private async Task ExecuteAsync()
    {
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            _txtOutput.AppendText("ERR: Not connected.\r\n");
            return;
        }

        byte slave = (byte)_numSlave.Value;
        try
        {
            switch (_cmbFunc.SelectedIndex)
            {
                case 0:
                    ushort sub = ParseU16(_txtParam1.Text);
                    ushort data = ParseU16(_txtParam2.Text);
                    ushort echo = await session.DiagnosticsAsync(slave, sub, data);
                    _txtOutput.AppendText($"FC08 OK -> Echo: 0x{echo:X4} ({echo})\r\n");
                    break;
                case 1:
                    var ev = await session.GetCommEventCounterAsync(slave);
                    _txtOutput.AppendText($"FC11 OK -> Status: 0x{ev.Status:X4}, EventCount: {ev.EventCount}\r\n");
                    break;
                case 2:
                    var srv = await session.ReportServerIdAsync(slave);
                    _txtOutput.AppendText($"FC17 OK -> Run={(srv.RunIndicatorOn ? "ON" : "OFF")}, Text='{srv.Text}', Hex={ModbusCrcAndLrc.FormatHexBytes(srv.RawData)}\r\n");
                    break;
                case 3:
                    ushort addr = ParseU16(_txtParam1.Text);
                    ushort andM = ParseU16(_txtParam2.Text);
                    ushort orM = ParseU16(_txtParam3.Text);
                    await session.MaskWriteRegisterAsync(slave, addr, andM, orM);
                    _txtOutput.AppendText($"FC22 OK -> Addr={addr}, AND=0x{andM:X4}, OR=0x{orM:X4}\r\n");
                    break;
                case 4:
                    string[] rd = _txtParam1.Text.Split(',');
                    ushort rAddr = ParseU16(rd[0]);
                    ushort rQty = ParseU16(rd[1]);
                    ushort wAddr = ParseU16(_txtParam2.Text);
                    ushort[] wVals = _txtParam3.Text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(ParseU16).ToArray();
                    ushort[] res = await session.ReadWriteMultipleRegistersAsync(slave, rAddr, rQty, wAddr, wVals);
                    _txtOutput.AppendText($"FC23 OK -> Read[{rAddr}..{rAddr + rQty - 1}]: {string.Join(", ", res)}\r\n");
                    break;
                case 5:
                    byte code = (byte)ParseU16(_txtParam1.Text);
                    byte objId = (byte)ParseU16(_txtParam2.Text);
                    var devId = await session.ReadDeviceIdentificationAsync(slave, code, objId);
                    _txtOutput.AppendText($"FC43/14 OK -> Conformity=0x{devId.ConformityLevel:X2}, More={devId.MoreFollows}\r\n");
                    foreach (var kv in devId.Objects)
                        _txtOutput.AppendText($"   Obj 0x{kv.Key:X2}: {kv.Value}\r\n");
                    break;
            }
        }
        catch (Exception ex)
        {
            _txtOutput.AppendText($"ERR: {ex.Message}\r\n");
        }
    }

    private static ushort ParseU16(string s)
    {
        s = s.Trim();
        return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToUInt16(s[2..], 16)
            : ushort.Parse(s, CultureInfo.InvariantCulture);
    }
}
