using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class ScanDialog : Form
{
    private readonly Func<ModbusSession?> _sessionProvider;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private CancellationTokenSource? _cts;

    // Address Scan controls
    private readonly NumericUpDown _numAddrSlave = new() { Minimum = 1, Maximum = 255, Value = 1, Width = 60 };
    private readonly ComboBox _cmbAddrFn = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly NumericUpDown _numAddrStart = new() { Minimum = 0, Maximum = 65535, Value = 0, Width = 75 };
    private readonly NumericUpDown _numAddrEnd = new() { Minimum = 0, Maximum = 65535, Value = 30, Width = 75 };
    private readonly DataGridView _gridAddr = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly ProgressBar _prgAddr = new() { Dock = DockStyle.Bottom, Height = 18 };
    private List<AddressScanEntry> _addrResults = [];

    // Slave Scan controls
    private readonly NumericUpDown _numSlaveStart = new() { Minimum = 1, Maximum = 247, Value = 1, Width = 65 };
    private readonly NumericUpDown _numSlaveEnd = new() { Minimum = 1, Maximum = 247, Value = 10, Width = 65 };
    private readonly NumericUpDown _numSlaveProbeAddr = new() { Minimum = 0, Maximum = 65535, Value = 0, Width = 75 };
    private readonly DataGridView _gridSlave = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly ProgressBar _prgSlave = new() { Dock = DockStyle.Bottom, Height = 18 };
    private List<SlaveScanEntry> _slaveResults = [];

    public ScanDialog(Func<ModbusSession?> sessionProvider, bool openSlaveScanTab = false)
    {
        ContextHelp.Attach(this);
        _sessionProvider = sessionProvider;
        Text = "Address & Slave Scan";
        Size = new Size(740, 500);
        StartPosition = FormStartPosition.CenterParent;

        BuildAddressTab();
        BuildSlaveTab();
        _tabs.SelectedIndex = openSlaveScanTab ? 1 : 0;
        Controls.Add(_tabs);
        FormClosing += (_, _) => _cts?.Cancel();
    }

    private void BuildAddressTab()
    {
        var tab = new TabPage("Address Scan (Alt+A)");
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6) };
        _cmbAddrFn.Items.AddRange([ModbusFunction.ReadHoldingRegisters, ModbusFunction.ReadInputRegisters, ModbusFunction.ReadCoils, ModbusFunction.ReadDiscreteInputs]);
        _cmbAddrFn.SelectedIndex = 0;

        var btnStart = new Button { Text = "Scan", Width = 70 };
        var btnStop = new Button { Text = "Stop", Width = 70 };
        var btnExport = new Button { Text = "Export CSV...", AutoSize = true };

        btnStart.Click += async (_, _) => await RunAddressScanAsync();
        btnStop.Click += (_, _) => _cts?.Cancel();
        btnExport.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "address-scan.csv" };
            if (sfd.ShowDialog(this) == DialogResult.OK) ScanService.ExportAddressScanCsv(sfd.FileName, _addrResults);
        };

        top.Controls.AddRange([
            new Label { Text = "Slave:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, _numAddrSlave,
            new Label { Text = "FC:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _cmbAddrFn,
            new Label { Text = "From:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numAddrStart,
            new Label { Text = "To:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numAddrEnd,
            btnStart, btnStop, btnExport
        ]);

        _gridAddr.Columns.Add("Address", "Address");
        _gridAddr.Columns.Add("Success", "OK");
        _gridAddr.Columns.Add("Value", "Value");
        _gridAddr.Columns.Add("Status", "Status");

        tab.Controls.Add(_gridAddr);
        tab.Controls.Add(top);
        tab.Controls.Add(_prgAddr);
        _tabs.TabPages.Add(tab);
    }

    private void BuildSlaveTab()
    {
        var tab = new TabPage("Slave ID Scan");
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6) };
        var btnStart = new Button { Text = "Scan", Width = 70 };
        var btnStop = new Button { Text = "Stop", Width = 70 };
        var btnExport = new Button { Text = "Export CSV...", AutoSize = true };

        btnStart.Click += async (_, _) => await RunSlaveScanAsync();
        btnStop.Click += (_, _) => _cts?.Cancel();
        btnExport.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "slave-scan.csv" };
            if (sfd.ShowDialog(this) == DialogResult.OK) ScanService.ExportSlaveScanCsv(sfd.FileName, _slaveResults);
        };

        top.Controls.AddRange([
            new Label { Text = "Start ID:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, _numSlaveStart,
            new Label { Text = "End ID:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numSlaveEnd,
            new Label { Text = "Probe Addr:", AutoSize = true, Padding = new Padding(4, 5, 0, 0) }, _numSlaveProbeAddr,
            btnStart, btnStop, btnExport
        ]);

        _gridSlave.Columns.Add("SlaveId", "Slave ID");
        _gridSlave.Columns.Add("Responded", "Responded");
        _gridSlave.Columns.Add("LatencyMs", "Latency (ms)");
        _gridSlave.Columns.Add("Status", "Status");

        tab.Controls.Add(_gridSlave);
        tab.Controls.Add(top);
        tab.Controls.Add(_prgSlave);
        _tabs.TabPages.Add(tab);
    }

    private async Task RunAddressScanAsync()
    {
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            MessageBox.Show(this, "Not connected.", "Scan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        ushort start = (ushort)_numAddrStart.Value;
        ushort end = (ushort)_numAddrEnd.Value;
        if (end - start > 500 && MessageBox.Show(this, $"Scanning {end - start + 1} addresses may take a while. Continue?", "Large Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _gridAddr.Rows.Clear();
        _addrResults.Clear();
        _prgAddr.Value = 0;
        _prgAddr.Maximum = Math.Max(1, end - start + 1);

        var progress = new Progress<(int Done, int Total, AddressScanEntry Latest)>(p =>
        {
            _prgAddr.Value = Math.Min(_prgAddr.Maximum, p.Done);
            int idx = _gridAddr.Rows.Add(p.Latest.Address, p.Latest.Success ? "Yes" : "No", p.Latest.Value, p.Latest.Status);
            if (!p.Latest.Success) _gridAddr.Rows[idx].DefaultCellStyle.ForeColor = Color.Crimson;
        });

        try
        {
            _addrResults = await ScanService.ScanAddressesAsync(session, (byte)_numAddrSlave.Value, (ModbusFunction)_cmbAddrFn.SelectedItem!, start, end, progress, _cts.Token);
        }
        catch (OperationCanceledException) { }
    }

    private async Task RunSlaveScanAsync()
    {
        var session = _sessionProvider();
        if (session is null || !session.IsConnected)
        {
            MessageBox.Show(this, "Not connected.", "Scan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        byte start = (byte)_numSlaveStart.Value;
        byte end = (byte)_numSlaveEnd.Value;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _gridSlave.Rows.Clear();
        _slaveResults.Clear();
        _prgSlave.Value = 0;
        _prgSlave.Maximum = Math.Max(1, end - start + 1);

        var progress = new Progress<(int Done, int Total, SlaveScanEntry Latest)>(p =>
        {
            _prgSlave.Value = Math.Min(_prgSlave.Maximum, p.Done);
            int idx = _gridSlave.Rows.Add(p.Latest.SlaveId, p.Latest.Responded ? "Yes" : "No", $"{p.Latest.LatencyMs:F1}", p.Latest.Status);
            _gridSlave.Rows[idx].DefaultCellStyle.ForeColor = p.Latest.Responded ? Color.DarkGreen : Color.Gray;
        });

        try
        {
            _slaveResults = await ScanService.ScanSlavesAsync(session, start, end, ModbusFunction.ReadHoldingRegisters, (ushort)_numSlaveProbeAddr.Value, progress, _cts.Token);
        }
        catch (OperationCanceledException) { }
    }
}
