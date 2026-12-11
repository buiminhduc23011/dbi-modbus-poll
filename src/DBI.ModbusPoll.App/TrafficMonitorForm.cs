using System.Text;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class TrafficMonitorForm : Form
{
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f), HorizontalScrollbar = true };
    private readonly CheckBox _chkStop = new() { Text = "Stop", AutoSize = true };
    private readonly CheckBox _chkStopOnError = new() { Text = "Stop on Error", AutoSize = true };
    private readonly CheckBox _chkLogFile = new() { Text = "Log to File", AutoSize = true };
    private string? _logFilePath;
    private long _seq;

    public TrafficMonitorForm()
    {
        Text = "Communication Traffic";
        Size = new Size(760, 420);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 4, 6, 4) };
        var btnClear = new Button { Text = "Clear", AutoSize = true };
        var btnCopy = new Button { Text = "Copy", AutoSize = true };
        var btnSave = new Button { Text = "Save...", AutoSize = true };

        btnClear.Click += (_, _) => _list.Items.Clear();
        btnCopy.Click += (_, _) =>
        {
            if (_list.Items.Count == 0) return;
            Clipboard.SetText(string.Join(Environment.NewLine, _list.Items.Cast<string>()));
        };
        btnSave.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog { Filter = "Text Log|*.txt|All files|*.*", FileName = "modbus-traffic.txt" };
            if (sfd.ShowDialog(this) == DialogResult.OK)
                File.WriteAllLines(sfd.FileName, _list.Items.Cast<string>(), Encoding.UTF8);
        };
        _chkLogFile.CheckedChanged += (_, _) =>
        {
            if (_chkLogFile.Checked && string.IsNullOrEmpty(_logFilePath))
            {
                using var sfd = new SaveFileDialog { Filter = "Text Log|*.txt", FileName = "traffic-capture.txt" };
                if (sfd.ShowDialog(this) == DialogResult.OK) _logFilePath = sfd.FileName;
                else _chkLogFile.Checked = false;
            }
        };

        top.Controls.AddRange([_chkStop, _chkStopOnError, btnClear, btnCopy, btnSave, _chkLogFile]);
        Controls.Add(_list);
        Controls.Add(top);
    }

    public void AppendRecord(ModbusTrafficRecord record)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendRecord(record));
            return;
        }

        if (_chkStop.Checked) return;
        string dir = record.IsTransmit ? "Tx" : "Rx";
        string line = $"{++_seq:D6}-{record.Timestamp.ToLocalTime():HH:mm:ss.fff} [{record.Transport}] {dir}: {record.Hex}";
        if (!string.IsNullOrEmpty(record.Decoded)) line += $"  // {record.Decoded}";
        if (!string.IsNullOrEmpty(record.Error)) line += $"  [ERR: {record.Error}]";

        _list.BeginUpdate();
        if (_list.Items.Count > 5000) _list.Items.RemoveAt(0);
        _list.Items.Add(line);
        _list.TopIndex = _list.Items.Count - 1;
        _list.EndUpdate();

        if (_chkLogFile.Checked && !string.IsNullOrEmpty(_logFilePath))
        {
            try { File.AppendAllText(_logFilePath, line + Environment.NewLine, Encoding.UTF8); } catch { }
        }

        if (_chkStopOnError.Checked && !string.IsNullOrEmpty(record.Error))
            _chkStop.Checked = true;
    }
}
