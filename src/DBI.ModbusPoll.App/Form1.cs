using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

public partial class Form1 : Form
{
    private readonly PollScheduler _scheduler = new();
    private readonly WriteSafetyService _safety = new();
    private readonly Dictionary<string, DataWindowForm> _windows = new();
    private List<ConnectionProfile> _recentConnections = [];

    private ConnectionProfile _activeProfile = new();
    private readonly List<ConnectionProfile> _profiles = [];
    private readonly ConnectionManager _connections = new();
    private ModbusSession? SelectedSession => _connections.GetSession(_activeProfile.Id);
    private string? _savedState;
    private static string RecentPath => Path.ChangeExtension(AutosavePath, "connections.json");
    private bool _closing;
    private bool _shutdownComplete;
    private TextLogService? _textLogger;
    private ExcelLogService? _excelLogger;
    private TrafficMonitorForm? _trafficForm;
    private ChartForm? _chartForm;
    private ChartConfig? _chartConfig;
    private LogSettings _logs = new();
    private TestCenterForm? _testCenterForm;

    private readonly ToolStripStatusLabel _lblConnState = new("Disconnected") { BorderSides = ToolStripStatusLabelBorderSides.Right };
    private readonly ToolStripStatusLabel _lblCounters = new("Tx: 0  Err: 0  Latency: 0 ms") { BorderSides = ToolStripStatusLabelBorderSides.Right };
    private readonly ToolStripStatusLabel _lblLogState = new("Log: Off") { BorderSides = ToolStripStatusLabelBorderSides.Right };
    private readonly ToolStripStatusLabel _lblHint = new("F3: Connect | F8: R/W Definition | F6: Read Once") { Spring = true, TextAlign = ContentAlignment.MiddleRight };
    private readonly ToolStripStatusLabel _lblVersion = new(AppInfo.FooterText)
    {
        IsLink = true,
        LinkColor = Color.FromArgb(37, 99, 235),
        ActiveLinkColor = Color.FromArgb(29, 78, 216),
        ToolTipText = $"Design by DBI — open {AppInfo.WebsiteUrl}"
    };

    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 500 };
    private readonly System.Windows.Forms.Timer _autosaveTimer = new() { Interval = 60_000 };
    private string? _workspacePath;
    private int _windowCounter;
    private static readonly string AutosavePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DBI", "ModbusPoll", "autosave.dbipoll");

    public Form1()
    {
        InitializeComponent();
        Icon = new Icon(typeof(Form1), "App.ico");
        _profiles.Add(_activeProfile);
        LoadRecentConnections();
        _connections.StateChanged += (_, _) => UpdateStatusBar();
        _connections.Traffic += (sender, record) =>
        {
            if (_trafficForm is { IsDisposed: false } monitor && sender is ModbusSession session)
                monitor.AppendRecord(record with { Transport = $"{session.Profile?.Id} {record.Transport}" });
        };
        Text = $"{AppInfo.ProductName} {AppInfo.VersionLabel}";
        IsMdiContainer = true;
        WindowState = FormWindowState.Maximized;

        BuildMenuToolbarAndStatus();
        _scheduler.BlockUpdated += OnBlockUpdated;
        _statusTimer.Tick += (_, _) => UpdateStatusBar();
        _statusTimer.Start();
        _autosaveTimer.Tick += (_, _) => TryAutosave();
        _autosaveTimer.Start();

        Load += async (_, _) =>
        {
            if (File.Exists(AutosavePath) &&
                MessageBox.Show(this, "An autosaved workspace draft was found. Recover it?", "Crash Recovery", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try { await LoadWorkspaceFromPath(AutosavePath); return; } catch { }
            }
            OpenNewDataWindow();
            _savedState = CaptureState();
        };

        FormClosing += async (_, e) =>
        {
            if (_shutdownComplete) return;
            e.Cancel = true;
            if (_closing || !ConfirmSave()) return;
            _closing = true;
            Enabled = false;
            await Task.Yield();
            _statusTimer.Stop();
            _autosaveTimer.Stop();
            if (!StopAllLogging())
            {
                Enabled = true;
                _closing = false;
                _statusTimer.Start();
                _autosaveTimer.Start();
                return;
            }
            await _scheduler.DisposeAsync();
            await _connections.DisposeAsync();
            try { if (File.Exists(AutosavePath)) File.Delete(AutosavePath); } catch { }
            _shutdownComplete = true;
            Close();
        };
    }

    private void BuildMenuToolbarAndStatus()
    {
        var menu = new MenuStrip();

        // File
        var mFile = new ToolStripMenuItem("&File");
        mFile.DropDownItems.Add(new ToolStripMenuItem("&New Window", null, (_, _) => OpenNewDataWindow()) { ShortcutKeys = Keys.Control | Keys.N });
        mFile.DropDownItems.Add(new ToolStripMenuItem("&Open Window (.dbipollwin)...", null, (_, _) => OpenWindowFile()));
        mFile.DropDownItems.Add(new ToolStripMenuItem("&Save Window...", null, (_, _) => SaveActiveWindowFile(false)) { ShortcutKeys = Keys.Control | Keys.S });
        mFile.DropDownItems.Add(new ToolStripMenuItem("Save Window &As...", null, (_, _) => SaveActiveWindowFile(true)));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(new ToolStripMenuItem("Open &Workspace (.dbipoll)...", null, async (_, _) => await OpenWorkspaceFile()));
        mFile.DropDownItems.Add(new ToolStripMenuItem("Save Wor&kspace...", null, (_, _) => SaveWorkspaceFile(false)));
        mFile.DropDownItems.Add(new ToolStripMenuItem("Save Workspace As...", null, (_, _) => SaveWorkspaceFile(true)));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(new ToolStripMenuItem("Import DBI Device &Profile...", null, (_, _) => ImportDeviceProfile()));
        mFile.DropDownItems.Add(new ToolStripMenuItem("Export &CSV...", null, (_, _) => ExportActiveCsv()));
        mFile.DropDownItems.Add(new ToolStripMenuItem("Export to Modbus &Slave (.mbs)...", null, (_, _) => ExportActiveMbs()));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(new ToolStripMenuItem("&Print...", null, (_, _) => ActiveDataWindow?.Print(false)) { ShortcutKeys = Keys.Control | Keys.P });
        mFile.DropDownItems.Add(new ToolStripMenuItem("Print Pre&view...", null, (_, _) => ActiveDataWindow?.Print(true)));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(new ToolStripMenuItem("E&xit", null, (_, _) => Close()));

        // Connection
        var mConn = new ToolStripMenuItem("&Connection");
        mConn.DropDownItems.Add(new ToolStripMenuItem("&Connect...", null, async (_, _) => await ShowConnectDialogAsync()) { ShortcutKeys = Keys.F3 });
        mConn.DropDownItems.Add(new ToolStripMenuItem("&Disconnect", null, async (_, _) => await DisconnectAsync()));

        mConn.DropDownItems.Add("Add Connection...", null, async (_, _) => await ShowConnectDialogAsync(true));
        var selectConnection = new ToolStripMenuItem("Select connection");
        selectConnection.DropDownOpening += (_, _) =>
        {
            selectConnection.DropDownItems.Clear();
            foreach (var profile in _profiles)
                selectConnection.DropDownItems.Add(new ToolStripMenuItem($"{profile.Name} [{profile.Id}]", null,
                    (_, _) => { _activeProfile = profile; UpdateStatusBar(); }) { Checked = profile.Id == _activeProfile.Id });
        };
        selectConnection.DropDownItems.Add("Connections");
        mConn.DropDownItems.Add(selectConnection);
        var recent = new ToolStripMenuItem("Recent connections");
        mConn.DropDownOpening += (_, _) =>
        {
            recent.DropDownItems.Clear();
            recent.Enabled = _recentConnections.Count > 0;
            foreach (var profile in _recentConnections)
                recent.DropDownItems.Add($"{profile.Name} ({profile.Summary})", null, async (_, _) => await ConnectProfileAsync(profile.Clone()));
        };
        mConn.DropDownItems.Add(recent);

        // Setup
        var mSetup = new ToolStripMenuItem("&Setup");
        mSetup.DropDownItems.Add(new ToolStripMenuItem("&Read/Write Definition...", null, (_, _) => ActiveDataWindow?.EditDefinition()) { ShortcutKeys = Keys.F8 });
        mSetup.DropDownItems.Add(new ToolStripMenuItem("Read/Write &Once", null, async (_, _) => await ReadOnceActiveAsync()) { ShortcutKeys = Keys.F6 });
        mSetup.DropDownItems.Add(new ToolStripSeparator());
        mSetup.DropDownItems.Add(new ToolStripMenuItem("Text &Logging...", null, (_, _) => StartTextLogging()) { ShortcutKeys = Keys.Alt | Keys.L });
        mSetup.DropDownItems.Add(new ToolStripMenuItem("E&xcel Logging (.xlsx)...", null, (_, _) => StartExcelLogging()) { ShortcutKeys = Keys.Alt | Keys.X });
        mSetup.DropDownItems.Add(new ToolStripMenuItem("Logging &Off", null, (_, _) => StopAllLogging()) { ShortcutKeys = Keys.Alt | Keys.O });
        mSetup.DropDownItems.Add(new ToolStripSeparator());
        mSetup.DropDownItems.Add(new ToolStripMenuItem("DBI Write &Safety & Audit...", null, (_, _) => { using var d = new WriteSafetyDialog(_safety.Policy); d.ShowDialog(this); }));

        // Display
        var mDisp = new ToolStripMenuItem("&Display");
        var mFmt = new ToolStripMenuItem("&Format (All 29 Formats)");
        foreach (DisplayFormat fmt in Enum.GetValues<DisplayFormat>())
        {
            var captured = fmt;
            mFmt.DropDownItems.Add(fmt.GetDisplayName(), null, (_, _) => ActiveDataWindow?.ApplyFormatToSelection(captured));
        }
        mDisp.DropDownItems.Add(mFmt);
        mDisp.DropDownItems.Add(new ToolStripMenuItem("&Font...", null, (_, _) => ActiveDataWindow?.ConfigureFont()));
        mDisp.DropDownItems.Add(new ToolStripMenuItem("&Scaling...", null, (_, _) => ActiveDataWindow?.ConfigureScaling()) { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S });
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Conditional &Colors...", null, (_, _) => ActiveDataWindow?.ConfigureColors()) { ShortcutKeys = Keys.Alt | Keys.Shift | Keys.C });
        mDisp.DropDownItems.Add(new ToolStripMenuItem("&Value Names...", null, (_, _) => ActiveDataWindow?.ConfigureValueNames()) { ShortcutKeys = Keys.Control | Keys.Shift | Keys.V });
        mDisp.DropDownItems.Add(new ToolStripSeparator());
        mDisp.DropDownItems.Add(new ToolStripMenuItem("&Real-Time Chart...", null, (_, _) => ShowChart()) { ShortcutKeys = Keys.Alt | Keys.R });
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Communication &Traffic...", null, (_, _) => ShowTrafficMonitor()));
        mDisp.DropDownItems.Add(new ToolStripSeparator());
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Toggle &Address in Cell", null, (_, _) => ActiveDataWindow?.ToggleAddressInCell()));
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Toggle &PLC Addresses (Base 1)", null, (_, _) => ActiveDataWindow?.TogglePlcAddresses()));
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Toggle &6-Digit Addresses", null, (_, _) => ActiveDataWindow?.ToggleSixDigitAddresses()));
        mDisp.DropDownItems.Add(new ToolStripMenuItem("Toggle &Hide Name Columns", null, (_, _) => ActiveDataWindow?.ToggleHideNameColumns()));

        // Function
        var mFunc = new ToolStripMenuItem("F&unction");
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Write Value...", null, (_, _) => ActiveDataWindow?.OpenWriteForSelected()));
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Test Center...", null, (_, _) => ShowTestCenter()) { ShortcutKeys = Keys.Alt | Keys.T });
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Address Scan...", null, (_, _) => ShowScanDialog(false)) { ShortcutKeys = Keys.Alt | Keys.A });
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Slave ID Scan...", null, (_, _) => ShowScanDialog(true)));
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Extended Functions (FC08/11/17/22/23/43)...", null, (_, _) => ShowExtendedFunctions()));
        mFunc.DropDownItems.Add(new ToolStripMenuItem("&Dynamic Write Simulation...", null, (_, _) => new DynamicWriteDialog(SelectedConnectionResolver()) { Icon = this.Icon, MdiParent = this }.Show()));

        // Window
        var mWin = new ToolStripMenuItem("&Window");
        mWin.DropDownItems.Add("Cascade", null, (_, _) => LayoutMdi(MdiLayout.Cascade));
        mWin.DropDownItems.Add("Tile Horizontal", null, (_, _) => LayoutMdi(MdiLayout.TileHorizontal));
        mWin.DropDownItems.Add("Tile Vertical", null, (_, _) => LayoutMdi(MdiLayout.TileVertical));
        mWin.DropDownItems.Add("Close All", null, (_, _) => { foreach (var f in MdiChildren) f.Close(); });

        // Help
        var mHelp = new ToolStripMenuItem("&Help");
        mHelp.DropDownItems.Add(new ToolStripMenuItem("Shortcuts & Help", null, (_, _) => ShowHelp()) { ShortcutKeys = Keys.F1 });
        mHelp.DropDownItems.Add(new ToolStripSeparator());
        mHelp.DropDownItems.Add(new ToolStripMenuItem("DBI &Website", null, (_, _) => AppInfo.OpenWebsite()));
        mHelp.DropDownItems.Add(new ToolStripMenuItem("&About DBI Modbus Poll", null, (_, _) => ShowAbout()));

        menu.Items.AddRange([mFile, mConn, mSetup, mDisp, mFunc, mWin, mHelp]);
        MainMenuStrip = menu;

        var toolbar = new ToolStrip();
        toolbar.Items.Add(new ToolStripButton("New", null, (_, _) => OpenNewDataWindow()));
        toolbar.Items.Add(new ToolStripButton("Open WS", null, async (_, _) => await OpenWorkspaceFile()));
        toolbar.Items.Add(new ToolStripButton("Save WS", null, (_, _) => SaveWorkspaceFile(false)));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(new ToolStripButton("Connect (F3)", null, async (_, _) => await ShowConnectDialogAsync()));
        toolbar.Items.Add(new ToolStripButton("Disconnect", null, async (_, _) => await DisconnectAsync()));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(new ToolStripButton("R/W Def (F8)", null, (_, _) => ActiveDataWindow?.EditDefinition()));
        toolbar.Items.Add(new ToolStripButton("Read Once (F6)", null, async (_, _) => await ReadOnceActiveAsync()));
        toolbar.Items.Add(new ToolStripButton("Write", null, (_, _) => ActiveDataWindow?.OpenWriteForSelected()));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(new ToolStripButton("Traffic", null, (_, _) => ShowTrafficMonitor()));
        toolbar.Items.Add(new ToolStripButton("Chart", null, (_, _) => ShowChart()));
        toolbar.Items.Add(new ToolStripButton("Test Center", null, (_, _) => ShowTestCenter()));
        toolbar.Items.Add(new ToolStripButton("Scan", null, (_, _) => ShowScanDialog(false)));

        var status = new StatusStrip();
        status.Items.AddRange([_lblConnState, _lblCounters, _lblLogState, _lblHint, _lblVersion]);
        _lblVersion.Click += (_, _) => AppInfo.OpenWebsite();

        Controls.Add(status);
        Controls.Add(toolbar);
        Controls.Add(menu);
    }

    private DataWindowForm? ActiveDataWindow => ActiveMdiChild as DataWindowForm;

    private DataWindowForm OpenNewDataWindow(PollBlock? existing = null)
    {
        var block = existing ?? new PollBlock
        {
            Name = $"Mbpoll{++_windowCounter}",
            ConnectionId = _activeProfile.Id
        };

        var win = new DataWindowForm(
            block,
            () => _connections.GetSession(block.ConnectionId),
            _safety,
            updated => _scheduler.RegisterOrUpdate(updated, () => _connections.GetSession(updated.ConnectionId)),
            (key, title) =>
            {
                ShowChart();
                if (_chartForm?.LinkSeries(key, title) == false) MessageBox.Show(this, "The chart already has 12 series.", "Chart");
            },
            (key, _, val) => _chartForm?.AddSample(key, DateTime.Now, val))
        {
            Icon = this.Icon,
            MdiParent = this
        };

        _windows[block.Id] = win;
        win.FormClosed += (_, _) =>
        {
            _windows.Remove(block.Id);
            _scheduler.Unregister(block.Id);
        };
        _scheduler.RegisterOrUpdate(block, () => _connections.GetSession(block.ConnectionId));
        win.Show();
        return win;
    }

    private void OnBlockUpdated(object? sender, BlockSnapshot snapshot)
    {
        if (InvokeRequired) { if (IsHandleCreated && !_closing) BeginInvoke(() => OnBlockUpdated(sender, snapshot)); return; }
        if (!_closing && _windows.TryGetValue(snapshot.BlockId, out var win))
        {
            win.UpdateSnapshot(snapshot);
            _textLogger?.LogSnapshot(win.Block, snapshot);
            _excelLogger?.LogSnapshot(win.Block, snapshot);
        }
    }

    private async Task ShowConnectDialogAsync(bool add = false)
    {
        using var dlg = new ConnectionDialog(add ? null : _activeProfile);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await ConnectProfileAsync(dlg.ResultProfile);
    }

    private void LoadRecentConnections()
    {
        _recentConnections.Clear();
        try
        {
            if (!File.Exists(RecentPath)) return;
            var stored = System.Text.Json.JsonSerializer.Deserialize<List<ConnectionProfile>>(File.ReadAllText(RecentPath), WorkspaceService.JsonOptions) ?? [];
            if (stored.Count > 0) _recentConnections = RecentConnectionList.Merge(stored.Skip(1), stored[0]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
    }

    private async Task ConnectProfileAsync(ConnectionProfile profile)
    {
        _activeProfile = profile;
        _profiles.RemoveAll(p => p.Id == _activeProfile.Id);
        _profiles.Add(_activeProfile);
        _recentConnections = RecentConnectionList.Merge(_recentConnections, _activeProfile.Clone());
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RecentPath)!);
            File.WriteAllText(RecentPath, System.Text.Json.JsonSerializer.Serialize(_recentConnections, WorkspaceService.JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _lblHint.Text = ex.Message; }
        try
        {
            if (!await _connections.ConnectAsync(profile))
            {
                var error = _connections.GetLastConnectError(profile.Id);
                MessageBox.Show(this,
                    $"Cannot connect to {profile.Summary}.\n{error?.Message}\nAuto-reconnect is enabled; retrying in the background.",
                    "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Connection Error"); }
        UpdateStatusBar();
    }

    private Func<ModbusSession?> SelectedConnectionResolver()
    {
        var id = _activeProfile.Id;
        return () => _connections.GetSession(id);
    }

    private Task DisconnectAsync() => _connections.DisconnectAsync(_activeProfile.Id);

    private async Task ReadOnceActiveAsync()
    {
        if (ActiveDataWindow is null) return;
        await _scheduler.PollOnceAsync(ActiveDataWindow.Block.Id);
    }

    private void UpdateStatusBar()
    {
        if (_closing || IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            BeginInvoke(UpdateStatusBar);
            return;
        }

        if (_excelLogger?.LastFlushError is { } error) _lblLogState.Text = $"Excel flush: {error}";
        var session = SelectedSession;
        if (session is null)
        {
            _lblConnState.Text = "Disconnected";
            _lblCounters.Text = "Tx: 0  Err: 0  Latency: 0 ms";
        }
        else
        {
            _lblConnState.Text = $"{session.State} ({_activeProfile.Summary})";
            var d = session.Diagnostics;
            _lblCounters.Text = $"Tx: {d.TxCount}  Err: {d.ErrorCount}  Exc: {d.ExceptionCount}  Latency: {d.LastLatencyMs:F1} ms";
        }
    }

    private void ShowTrafficMonitor()
    {
        if (_trafficForm is null || _trafficForm.IsDisposed)
            _trafficForm = new TrafficMonitorForm { Icon = this.Icon, MdiParent = this };
        _trafficForm.Show();
        _trafficForm.BringToFront();
    }

    private void ShowChart()
    {
        if (_chartForm is null || _chartForm.IsDisposed)
            {
            var chart = new ChartForm(_chartConfig) { Icon = this.Icon, MdiParent = this };
            _chartForm = chart;
            chart.FormClosed += (_, _) => { _chartConfig = chart.CaptureSettings(false); _chartForm = null; };
        }
        _chartForm.Show();
        _chartForm.BringToFront();
    }

    private void ShowTestCenter()
    {
        if (_testCenterForm is null || _testCenterForm.IsDisposed)
            _testCenterForm = new TestCenterForm(() => SelectedSession) { Icon = this.Icon, MdiParent = this };
        _testCenterForm.Show();
        _testCenterForm.BringToFront();
    }

    private void ShowScanDialog(bool slaveTab)
    {
        using var dlg = new ScanDialog(() => SelectedSession, slaveTab);
        dlg.ShowDialog(this);
    }

    private void ShowExtendedFunctions()
    {
        using var dlg = new ExtendedFunctionsDialog(() => SelectedSession);
        dlg.ShowDialog(this);
    }

    private void StartTextLogging()
    {
        using var dlg = new LogSetupDialog(excelMode: false, _logs.Text);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _textLogger?.Dispose();
        _textLogger = new TextLogService(dlg.ResultConfig);
        _logs.Text = dlg.ResultConfig;
        _lblLogState.Text = $"Text Log: {Path.GetFileName(_textLogger.CurrentFilePath)}";
    }

    private void StartExcelLogging()
    {
        using var dlg = new LogSetupDialog(excelMode: true, new TextLogConfig { FilePath = _logs.ExcelPath ?? "" }, _logs.ExcelMaxRows);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { _excelLogger?.Dispose(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show(this, ex.Message, "Excel log"); return; }
        _logs.ExcelMaxRows = dlg.ExcelMaxRows;
        _excelLogger = new ExcelLogService(dlg.ResultConfig.FilePath, _logs.ExcelMaxRows);
        _logs.ExcelPath = dlg.ResultConfig.FilePath;
        _lblLogState.Text = $"Excel Log: {Path.GetFileName(_excelLogger.FilePath)}";
    }

    private bool StopAllLogging()
    {
        _textLogger?.Dispose();
        _textLogger = null;
        try { _excelLogger?.Dispose(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Close the workbook or free the output path, then stop logging again.\n{ex.Message}", "Excel log");
            return false;
        }
        _excelLogger = null;
        _lblLogState.Text = "Log: Off";
        return true;
    }

    private void OpenWindowFile()
    {
        using var ofd = new OpenFileDialog { Filter = "DBI Poll Window|*.dbipollwin|All files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var block = WorkspaceService.LoadWindow(ofd.FileName);
            if (!_profiles.Any(p => p.Id == block.ConnectionId)) block.ConnectionId = _activeProfile.Id;
            var win = OpenNewDataWindow(block);
            win.FilePath = ofd.FileName;
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Open Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SaveActiveWindowFile(bool saveAs)
    {
        var win = ActiveDataWindow;
        if (win is null) return;
        string? path = saveAs ? null : win.FilePath;
        if (string.IsNullOrEmpty(path))
        {
            using var sfd = new SaveFileDialog { Filter = "DBI Poll Window|*.dbipollwin", FileName = $"{win.Block.Name}.dbipollwin" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            path = sfd.FileName;
        }
        win.SaveLayoutToBlock();
        WorkspaceService.SaveWindow(path, win.Block);
        win.FilePath = path;
    }

    private async Task OpenWorkspaceFile()
    {
        using var ofd = new OpenFileDialog { Filter = "DBI Poll Workspace|*.dbipoll|All files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try { await LoadWorkspaceFromPath(ofd.FileName); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Open Workspace Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadWorkspaceFromPath(string path)
    {
        if (!ConfirmSave()) return;
        var ws = WorkspaceService.LoadWorkspace(path);
        if (!StopAllLogging()) return;
        foreach (var child in MdiChildren) child.Close();
        foreach (var profile in _profiles.ToArray()) await _connections.DisconnectAsync(profile.Id);
        _profiles.Clear();
        _profiles.AddRange(ws.Connections);
        if (_profiles.Count == 0) _profiles.Add(new ConnectionProfile());
        _activeProfile = _profiles[0];
        if (_profiles.Count == 1)
            foreach (var block in ws.Blocks) block.ConnectionId = _activeProfile.Id;
        foreach (var block in ws.Blocks) OpenNewDataWindow(block);
        _chartConfig = ws.Chart;
        _logs = ws.Logs ?? new();
        if (_chartConfig?.Open == true) ShowChart();
        bool recovered = string.Equals(path, AutosavePath, StringComparison.OrdinalIgnoreCase);
        _workspacePath = recovered ? null : path;
        _savedState = recovered ? string.Empty : CaptureState();
    }

    private bool SaveWorkspaceFile(bool saveAs)
    {
        string? path = saveAs ? null : _workspacePath;
        if (string.IsNullOrEmpty(path))
        {
            using var sfd = new SaveFileDialog { Filter = "DBI Poll Workspace|*.dbipoll", FileName = "workspace.dbipoll" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return false;
            path = sfd.FileName;
        }
        try { WorkspaceService.SaveWorkspace(path, BuildWorkspaceDocument()); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Save workspace"); return false; }
        _workspacePath = path;
        _savedState = CaptureState();
        return true;
    }

    private string CaptureState()
    {
        var doc = BuildWorkspaceDocument();
        return System.Text.Json.JsonSerializer.Serialize(new { doc.Connections, doc.Blocks, doc.Chart, doc.Logs }, WorkspaceService.JsonOptions);
    }

    private bool ConfirmSave()
    {
        if (_savedState is null || _savedState == CaptureState()) return true;
        return MessageBox.Show(this, "Save changes to this workspace?", "Workspace", MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question) switch { DialogResult.Yes => SaveWorkspaceFile(false), DialogResult.No => true, _ => false };
    }

    private WorkspaceDocument BuildWorkspaceDocument()
    {
        var blocks = new List<PollBlock>();
        foreach (var win in _windows.Values)
        {
            win.SaveLayoutToBlock();
            blocks.Add(win.Block);
        }
        return new WorkspaceDocument
        {
            Connections = [.. _profiles],
            Chart = _chartForm?.CaptureSettings(true) ?? _chartConfig,
            Logs = _logs,
            Blocks = blocks
        };
    }

    private void TryAutosave()
    {
        try
        {
            if (_windows.Count > 0)
                WorkspaceService.SaveWorkspace(AutosavePath, BuildWorkspaceDocument());
        }
        catch { }
    }

    private void ImportDeviceProfile()
    {
        using var ofd = new OpenFileDialog { Filter = "DBI Device Profile|*.json;*.dbiprofile|All files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var profile = WorkspaceService.LoadDeviceProfile(ofd.FileName);
            var blocks = WorkspaceService.BuildBlocksFromProfile(profile, _activeProfile.Id);
            foreach (var b in blocks) OpenNewDataWindow(b);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Profile Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ExportActiveCsv()
    {
        var win = ActiveDataWindow;
        if (win is null) return;
        using var sfd = new SaveFileDialog { Filter = "Comma-separated|*.csv|Semicolon-separated|*.csv|Tab-separated|*.tsv", FileName = win.Block.Name };
        if (sfd.ShowDialog(this) == DialogResult.OK)
            WorkspaceService.ExportCsv(sfd.FileName, win.Block, win.LatestSnapshot, sfd.FilterIndex switch { 2 => ';', 3 => '\t', _ => ',' });
    }

    private void ExportActiveMbs()
    {
        var win = ActiveDataWindow;
        if (win is null) return;
        using var sfd = new SaveFileDialog { Filter = "DBI Modbus Slave|*.mbs", FileName = $"{win.Block.Name}.mbs" };
        if (sfd.ShowDialog(this) == DialogResult.OK)
            WorkspaceService.ExportMbs(sfd.FileName, win.Block, win.LatestSnapshot);
    }

    private void ShowHelp() => ContextHelp.ShowTopic(ActiveMdiChild ?? this);

    private void ShowAbout()
    {
        using var dialog = new AboutDialog(Icon);
        dialog.ShowDialog(this);
    }
}
