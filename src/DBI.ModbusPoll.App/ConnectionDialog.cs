using System.IO.Ports;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public sealed class ConnectionDialog : Form
{
    private readonly ComboBox _cmbTransport = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtHost = new();
    private readonly NumericUpDown _numPort = new() { Minimum = 1, Maximum = 65535, Value = 502 };
    private readonly CheckBox _chkTlsInsecure = new() { AutoSize = true, Text = "Allow insecure TLS certificate (warning)" };
    private readonly TextBox _txtClientCert = new();

    private readonly ComboBox _cmbComPort = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly ComboBox _cmbBaud = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly ComboBox _cmbDataBits = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cmbParity = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cmbStopBits = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cmbHandshake = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _chkRts = new() { AutoSize = true, Text = "RTS Toggle (RS-485)" };
    private readonly CheckBox _chkDtr = new() { AutoSize = true, Text = "DTR Enable" };
    private readonly NumericUpDown _pre = new() { Maximum = 60000 };
    private readonly NumericUpDown _post = new() { Maximum = 60000 };
    private readonly CheckBox _keepAlive = new() { Text = "TCP KeepAlive", AutoSize = true };
    private readonly CheckBox _chkRemoveEcho = new() { AutoSize = true, Text = "Remove Echo" };

    private readonly NumericUpDown _numConnectTimeout = new() { Minimum = 100, Maximum = 60000, Value = 3000 };
    private readonly NumericUpDown _numResponseTimeout = new() { Minimum = 50, Maximum = 100000, Value = 1000 };
    private readonly NumericUpDown _numInterFrame = new() { Minimum = 0, Maximum = 5000, Value = 20 };
    private readonly NumericUpDown _numRetries = new() { Minimum = 0, Maximum = 3, Value = 0 };
    private readonly CheckBox _chkAutoReconnect = new() { AutoSize = true, Text = "Auto Reconnect", Checked = true };

    private readonly GroupBox _grpNetwork = new() { AutoSize = true, Text = "TCP / UDP / TLS Settings", Dock = DockStyle.Fill };
    private readonly GroupBox _grpSerial = new() { AutoSize = true, Text = "Serial Port Settings", Dock = DockStyle.Fill };

    public ConnectionProfile ResultProfile { get; private set; }

    public ConnectionDialog(ConnectionProfile? existing = null)
    {
        ResultProfile = existing?.Clone() ?? new ConnectionProfile();
        Text = "Connection Setup (F3)";
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(680, 615);

        ContextHelp.Attach(this);
        BuildLayout();
        LoadFromProfile(ResultProfile);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Top: Name & Transport
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _cmbTransport.Items.AddRange(Enum.GetValues<ModbusTransportType>().Cast<object>().ToArray());
        _cmbTransport.SelectedIndexChanged += (_, _) => UpdatePanelStates();
        _txtName.Dock = DockStyle.Fill;
        _cmbTransport.Dock = DockStyle.Fill;
        top.Controls.Add(new Label { Text = "Connection Name:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        top.Controls.Add(_txtName, 1, 0);
        top.Controls.Add(new Label { Text = "Connection Type:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        top.Controls.Add(_cmbTransport, 1, 1);
        root.Controls.Add(top, 0, 0);

        // Network Group
        var net = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6), ColumnCount = 4, RowCount = 3 };
        net.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        net.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        net.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        net.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        _txtHost.Dock = DockStyle.Fill;
        _numPort.Dock = DockStyle.Fill;
        _txtClientCert.Dock = DockStyle.Fill;
        _chkTlsInsecure.AutoSize = true;
        net.Controls.Add(new Label { Text = "IP / Hostname:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        net.Controls.Add(_txtHost, 1, 0);
        net.Controls.Add(new Label { Text = "Port:", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
        net.Controls.Add(_numPort, 3, 0);
        net.Controls.Add(new Label { Text = "TLS Client Cert:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        net.Controls.Add(_txtClientCert, 1, 1);
        net.SetColumnSpan(_txtClientCert, 3);
        net.Controls.Add(_chkTlsInsecure, 1, 2);
        net.SetColumnSpan(_chkTlsInsecure, 2);
        net.Controls.Add(_keepAlive, 3, 2);
        _grpNetwork.Controls.Add(net);
        root.Controls.Add(_grpNetwork, 0, 1);

        // Serial Group
        var ser = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6), ColumnCount = 4, RowCount = 5 };
        ser.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ser.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        RefreshComPorts();
        _cmbBaud.Items.AddRange(["300", "1200", "2400", "4800", "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600"]);
        _cmbDataBits.Items.AddRange([7, 8]);
        _cmbParity.Items.AddRange(Enum.GetValues<Parity>().Cast<object>().ToArray());
        _cmbStopBits.Items.AddRange([StopBits.One, StopBits.Two]);
        _cmbHandshake.Items.AddRange(Enum.GetValues<Handshake>().Cast<object>().ToArray());

        _cmbComPort.Dock = DockStyle.Fill;
        _cmbBaud.Dock = DockStyle.Fill;
        _cmbDataBits.Dock = DockStyle.Fill;
        _cmbParity.Dock = DockStyle.Fill;
        _cmbStopBits.Dock = DockStyle.Fill;
        _cmbHandshake.Dock = DockStyle.Fill;

        var comPanel = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2 };
        comPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        comPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var btnRefresh = new Button { Text = "↻", Dock = DockStyle.Fill };
        btnRefresh.Click += (_, _) => RefreshComPorts();
        comPanel.Controls.Add(_cmbComPort, 0, 0);
        comPanel.Controls.Add(btnRefresh, 1, 0);

        ser.Controls.Add(new Label { Text = "COM Port:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        ser.Controls.Add(comPanel, 1, 0);
        ser.Controls.Add(new Label { Text = "Baud Rate:", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
        ser.Controls.Add(_cmbBaud, 3, 0);

        ser.Controls.Add(new Label { Text = "Data Bits:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        ser.Controls.Add(_cmbDataBits, 1, 1);
        ser.Controls.Add(new Label { Text = "Parity:", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 1);
        ser.Controls.Add(_cmbParity, 3, 1);

        ser.Controls.Add(new Label { Text = "Stop Bits:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        ser.Controls.Add(_cmbStopBits, 1, 2);
        ser.Controls.Add(new Label { Text = "Flow Control:", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 2);
        ser.Controls.Add(_cmbHandshake, 3, 2);

        var flags = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        flags.Controls.AddRange([_chkRts, _chkDtr, _chkRemoveEcho]);
        ser.Controls.Add(flags, 0, 3);
        ser.SetColumnSpan(flags, 4);
        ser.Controls.Add(new Label { AutoSize = true, Text = "RTS pre (ms)" }, 0, 4);
        ser.Controls.Add(_pre, 1, 4);
        ser.Controls.Add(new Label { AutoSize = true, Text = "RTS post (ms)" }, 2, 4);
        ser.Controls.Add(_post, 3, 4);
        _grpSerial.Controls.Add(ser);
        root.Controls.Add(_grpSerial, 0, 2);

        // Timing Group
        var grpTime = new GroupBox { Text = "Timeouts && Reconnect", Dock = DockStyle.Fill, AutoSize = true };
        var tim = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6), ColumnCount = 4 };
        tim.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tim.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _numConnectTimeout.Dock = DockStyle.Fill;
        _numResponseTimeout.Dock = DockStyle.Fill;
        _numInterFrame.Dock = DockStyle.Fill;
        _numRetries.Dock = DockStyle.Fill;
        tim.Controls.Add(new Label { Text = "Connect Timeout (ms):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        tim.Controls.Add(_numConnectTimeout, 1, 0);
        tim.Controls.Add(new Label { Text = "Response Timeout (ms):", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
        tim.Controls.Add(_numResponseTimeout, 3, 0);
        tim.Controls.Add(new Label { Text = "Delay Between Polls:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        tim.Controls.Add(_numInterFrame, 1, 1);
        tim.Controls.Add(new Label { Text = "Read Retries (0-3):", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 1);
        tim.Controls.Add(_numRetries, 3, 1);
        tim.Controls.Add(_chkAutoReconnect, 0, 2);
        tim.SetColumnSpan(_chkAutoReconnect, 2);
        grpTime.Controls.Add(tim);
        root.Controls.Add(grpTime, 0, 3);

        // Buttons
        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 85 };
        var btnOk = new Button { Text = "OK", Width = 85 };
        btnOk.Click += OnOkClick;
        btns.Controls.AddRange([btnCancel, btnOk]);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
        Load += (_, _) =>
        {
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, _cmbTransport.PreferredHeight + _cmbTransport.Margin.Vertical));
            comPanel.MinimumSize = new Size(0, _cmbComPort.PreferredHeight + _cmbComPort.Margin.Vertical);
        };
        DialogLayout.Attach(this, root, btns);
    }

    private void RefreshComPorts()
    {
        string current = _cmbComPort.Text;
        _cmbComPort.Items.Clear();
        string[] ports = SerialPort.GetPortNames();
        Array.Sort(ports, StringComparer.OrdinalIgnoreCase);
        _cmbComPort.Items.AddRange(ports);
        if (!string.IsNullOrWhiteSpace(current)) _cmbComPort.Text = current;
        else if (ports.Length > 0) _cmbComPort.SelectedIndex = 0;
        else _cmbComPort.Text = "COM1";
    }

    private void LoadFromProfile(ConnectionProfile p)
    {
        _keepAlive.Checked = p.KeepAlive;
        _pre.Value = Math.Clamp(p.RtsPreDelayMs, 0, 60000);
        _post.Value = Math.Clamp(p.RtsPostDelayMs, 0, 60000);
        _txtName.Text = p.Name;
        _cmbTransport.SelectedItem = p.Transport;
        _txtHost.Text = p.Host;
        _numPort.Value = Math.Clamp(p.Port, 1, 65535);
        _txtClientCert.Text = p.ClientCertificatePath ?? string.Empty;
        _chkTlsInsecure.Checked = p.AllowInsecureTls;

        _cmbComPort.Text = p.PortName;
        _cmbBaud.Text = p.BaudRate.ToString();
        _cmbDataBits.SelectedItem = p.DataBits;
        _cmbParity.SelectedItem = p.Parity;
        _cmbStopBits.SelectedItem = p.StopBits;
        _cmbHandshake.SelectedItem = p.Handshake;
        _chkRts.Checked = p.RtsToggle;
        _chkDtr.Checked = p.DtrEnable;
        _chkRemoveEcho.Checked = p.RemoveEcho;

        _numConnectTimeout.Value = Math.Clamp(p.ConnectTimeoutMs, 100, 60000);
        _numResponseTimeout.Value = Math.Clamp(p.ResponseTimeoutMs, 50, 100000);
        _numInterFrame.Value = Math.Clamp(p.InterFrameDelayMs, 0, 5000);
        _numRetries.Value = Math.Clamp(p.Retries, 0, 3);
        _chkAutoReconnect.Checked = p.AutoReconnect;
        UpdatePanelStates();
    }

    private void UpdatePanelStates()
    {
        var t = (ModbusTransportType)(_cmbTransport.SelectedItem ?? ModbusTransportType.Tcp);
        bool isSerial = t is ModbusTransportType.SerialRtu or ModbusTransportType.SerialAscii;
        bool isTls = t == ModbusTransportType.TcpTls;
        _grpSerial.Enabled = isSerial;
        _grpNetwork.Enabled = !isSerial;
        _txtClientCert.Enabled = isTls;
        _chkTlsInsecure.Enabled = isTls;
        if (isTls && _numPort.Value == 502) _numPort.Value = 802;
        else if (!isTls && _numPort.Value == 802) _numPort.Value = 502;
    }

    private void OnOkClick(object? sender, EventArgs e)
    {
        var t = (ModbusTransportType)(_cmbTransport.SelectedItem ?? ModbusTransportType.Tcp);
        if (!int.TryParse(_cmbBaud.Text, out int baud) || baud < 110)
        {
            MessageBox.Show(this, "Invalid baud rate.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ResultProfile.Name = string.IsNullOrWhiteSpace(_txtName.Text) ? $"{t} Connection" : _txtName.Text.Trim();
        ResultProfile.KeepAlive = _keepAlive.Checked;
        ResultProfile.RtsPreDelayMs = (int)_pre.Value;
        ResultProfile.RtsPostDelayMs = (int)_post.Value;
        ResultProfile.Transport = t;
        ResultProfile.Host = _txtHost.Text.Trim();
        ResultProfile.Port = (int)_numPort.Value;
        ResultProfile.ClientCertificatePath = string.IsNullOrWhiteSpace(_txtClientCert.Text) ? null : _txtClientCert.Text.Trim();
        ResultProfile.AllowInsecureTls = _chkTlsInsecure.Checked;
        ResultProfile.PortName = _cmbComPort.Text.Trim();
        ResultProfile.BaudRate = baud;
        ResultProfile.DataBits = (int)(_cmbDataBits.SelectedItem ?? 8);
        ResultProfile.Parity = (Parity)(_cmbParity.SelectedItem ?? Parity.Even);
        ResultProfile.StopBits = (StopBits)(_cmbStopBits.SelectedItem ?? StopBits.One);
        ResultProfile.Handshake = (Handshake)(_cmbHandshake.SelectedItem ?? Handshake.None);
        ResultProfile.RtsToggle = _chkRts.Checked;
        ResultProfile.DtrEnable = _chkDtr.Checked;
        ResultProfile.RemoveEcho = _chkRemoveEcho.Checked;
        ResultProfile.ConnectTimeoutMs = (int)_numConnectTimeout.Value;
        ResultProfile.ResponseTimeoutMs = (int)_numResponseTimeout.Value;
        ResultProfile.InterFrameDelayMs = (int)_numInterFrame.Value;
        ResultProfile.Retries = (int)_numRetries.Value;
        ResultProfile.AutoReconnect = _chkAutoReconnect.Checked;

        DialogResult = DialogResult.OK;
        Close();
    }
}
