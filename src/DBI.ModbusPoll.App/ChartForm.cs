using DBI.ModbusPoll.Core;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

namespace DBI.ModbusPoll.App;

public sealed class ChartSeries
{
    [Browsable(false)]
    public string Key { get; init; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Color Color { get; set; } = Color.RoyalBlue;
    public bool RightAxis { get; set; }
    public double Offset { get; set; }
    public bool Visible { get; set; } = true;
    [Browsable(false)]
    public List<(DateTime Timestamp, double Value)> Points { get; } = [];
}

public sealed class ChartForm : Form
{
    private static readonly Color[] Palette =
    [
        Color.RoyalBlue, Color.Crimson, Color.ForestGreen, Color.DarkOrange,
        Color.Purple, Color.Teal, Color.Brown, Color.DeepPink,
        Color.OliveDrab, Color.DarkCyan, Color.Indigo, Color.Goldenrod
    ];

    private readonly List<ChartSeries> _series = [];
    private readonly Panel _canvas;
    private readonly ListView _legend = new() { Dock = DockStyle.Right, Width = 230, View = View.Details, FullRowSelect = true, CheckBoxes = true };
    private readonly CheckBox _chkWhiteBg = new() { Text = "White Bg", Checked = true, AutoSize = true };
    private readonly CheckBox _chkAutoPan = new() { Text = "Auto Pan", Checked = true, AutoSize = true };
    private bool _running = true;
    private double _windowSeconds = 60;
    private double _panOffsetSeconds;
    private Point? _dragStart;
    private bool _isRightDrag;

    public ChartForm(ChartConfig? config = null)
    {
        ContextHelp.Attach(this);
        Text = "Real-Time Chart (Alt+R) — Max 12 Series";
        Size = new Size(920, 520);

        _canvas = new DoubleBufferedPanel { Dock = DockStyle.Fill };
        _canvas.Paint += OnCanvasPaint;
        _canvas.MouseDown += OnCanvasMouseDown;
        _canvas.MouseMove += OnCanvasMouseMove;
        _canvas.MouseUp += (_, _) => _dragStart = null;
        _canvas.MouseWheel += (_, e) =>
        {
            _windowSeconds = Math.Clamp(_windowSeconds * (e.Delta > 0 ? 0.8 : 1.25), 5, 3600);
            _canvas.Invalidate();
        };

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 4, 6, 4) };
        var btnStop = new Button { Text = "Stop", Width = 65 };
        var btnContinue = new Button { Text = "Continue", Width = 75 };
        var btnRestart = new Button { Text = "Restart", Width = 70 };
        var btnResetZoom = new Button { Text = "Reset Zoom", AutoSize = true };
        var btnExportCsv = new Button { Text = "Export CSV", AutoSize = true };
        var btnExportPng = new Button { Text = "Export PNG", AutoSize = true };

        btnStop.Click += (_, _) => _running = false;
        btnContinue.Click += (_, _) => _running = true;
        btnRestart.Click += (_, _) =>
        {
            foreach (var s in _series) s.Points.Clear();
            _running = true;
            _panOffsetSeconds = 0;
            _canvas.Invalidate();
        };
        btnResetZoom.Click += (_, _) => { _windowSeconds = 60; _panOffsetSeconds = 0; _canvas.Invalidate(); };
        btnExportCsv.Click += (_, _) => ExportCsv();
        btnExportPng.Click += (_, _) => ExportPng();
        _chkWhiteBg.CheckedChanged += (_, _) => _canvas.Invalidate();

        var settings = new Button { Text = "Series settings...", AutoSize = true };
        settings.Click += (_, _) => EditSeries();
        _legend.DoubleClick += (_, _) => EditSeries();
        top.AutoSize = true;
        top.Controls.AddRange([settings, btnStop, btnContinue, btnRestart, _chkAutoPan, _chkWhiteBg, btnResetZoom, btnExportCsv, btnExportPng]);

        _legend.Columns.Add("Series", 110);
        _legend.Columns.Add("Stats (Min/Avg/Max)", 115);
        _legend.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is ChartSeries s) { s.Visible = e.Item.Checked; _canvas.Invalidate(); }
        };

        Controls.Add(_canvas);
        Controls.Add(_legend);
        Controls.Add(top);
        if (config is null) return;
        _chkWhiteBg.Checked = config.WhiteBackground;
        _chkAutoPan.Checked = config.AutoPan;
        _windowSeconds = Math.Clamp(config.WindowSeconds, 5, 3600);
        foreach (var saved in config.Series.Take(12))
        {
            if (_series.Any(s => s.Key == saved.Key)) continue;
            LinkSeries(saved.Key, saved.Title, saved.RightAxis);
            var series = _series[^1];
            series.Color = Color.FromArgb(saved.ColorArgb);
            series.Offset = saved.Offset;
            series.Visible = saved.Visible;
            RefreshLegend(_legend.Items[_legend.Items.Count - 1], series);
        }
    }

    public ChartConfig CaptureSettings(bool open) => new()
    {
        Open = open, WhiteBackground = _chkWhiteBg.Checked, AutoPan = _chkAutoPan.Checked,
        WindowSeconds = _windowSeconds,
        Series = _series.Select(s => new ChartSeriesConfig(s.Key, s.Title, s.Color.ToArgb(), s.RightAxis, s.Offset, s.Visible)).ToList()
    };

    private void EditSeries()
    {
        if (_legend.SelectedItems.Count == 0)
        {
            MessageBox.Show(this, "Select a series in the legend first.", "Series settings");
            return;
        }
        var item = _legend.SelectedItems[0];
        var series = (ChartSeries)item.Tag!;
        using var dialog = new Form { Text = "Chart series settings", Size = new Size(400, 300), StartPosition = FormStartPosition.CenterParent };
        var properties = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = series, ToolbarVisible = false };
        properties.PropertyValueChanged += (_, _) => RefreshLegend(item, series);
        dialog.Controls.Add(properties);
        dialog.ShowDialog(this);
    }

    private void RefreshLegend(ListViewItem item, ChartSeries series)
    {
        item.Text = series.Title;
        item.ForeColor = series.Color;
        item.Checked = series.Visible;
        _canvas.Invalidate();
    }

    public bool LinkSeries(string key, string title, bool rightAxis = false)
    {
        if (_series.Any(s => s.Key == key)) return true;
        if (_series.Count >= 12) return false;
        var s = new ChartSeries
        {
            Key = key,
            Title = title,
            Color = Palette[_series.Count % Palette.Length],
            RightAxis = rightAxis
        };
        _series.Add(s);
        var item = new ListViewItem([s.Title, "--"]) { Checked = true, ForeColor = s.Color, Tag = s };
        _legend.Items.Add(item);
        return true;
    }

    public void AddSample(string key, DateTime timestamp, double value)
    {
        if (IsDisposed || !_running || double.IsNaN(value) || double.IsInfinity(value)) return;
        var s = _series.FirstOrDefault(x => x.Key == key);
        if (s is null) return;

        if (InvokeRequired)
        {
            BeginInvoke(() => AddSample(key, timestamp, value));
            return;
        }

        s.Points.Add((timestamp, value));
        if (s.Points.Count > 5000) s.Points.RemoveRange(0, s.Points.Count - 5000);
        UpdateLegendStats(s);
        _canvas.Invalidate();
    }

    private void UpdateLegendStats(ChartSeries s)
    {
        if (s.Points.Count == 0) return;
        double min = double.MaxValue, max = double.MinValue, sum = 0;
        foreach (var (_, v) in s.Points)
        {
            if (v < min) min = v;
            if (v > max) max = v;
            sum += v;
        }
        double avg = sum / s.Points.Count;
        foreach (ListViewItem item in _legend.Items)
        {
            if (ReferenceEquals(item.Tag, s))
            {
                item.SubItems[1].Text = $"{min:G4}/{avg:G4}/{max:G4}";
                break;
            }
        }
    }

    private void OnCanvasMouseDown(object? sender, MouseEventArgs e)
    {
        _dragStart = e.Location;
        _isRightDrag = e.Button == MouseButtons.Right;
    }

    private void OnCanvasMouseMove(object? sender, MouseEventArgs e)
    {
        if (_dragStart is null) return;
        int dx = e.X - _dragStart.Value.X;
        _dragStart = e.Location;
        if (_isRightDrag)
        {
            _chkAutoPan.Checked = false;
            _panOffsetSeconds += dx * (_windowSeconds / Math.Max(100, _canvas.Width));
            _canvas.Invalidate();
        }
        else if (e.Button == MouseButtons.Left && Math.Abs(dx) > 2)
        {
            _windowSeconds = Math.Clamp(_windowSeconds * (dx > 0 ? 0.96 : 1.04), 5, 3600);
            _canvas.Invalidate();
        }
    }

    private void OnCanvasPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = _chkWhiteBg.Checked ? Color.White : Color.FromArgb(24, 24, 28);
        Color fg = _chkWhiteBg.Checked ? Color.Black : Color.Gainsboro;
        Color grid = _chkWhiteBg.Checked ? Color.FromArgb(230, 230, 230) : Color.FromArgb(50, 50, 58);
        g.Clear(bg);

        Rectangle plot = new(60, 20, Math.Max(40, _canvas.Width - 120), Math.Max(40, _canvas.Height - 55));
        using var gridPen = new Pen(grid);
        using var borderPen = new Pen(fg);
        using var textBrush = new SolidBrush(fg);

        for (int i = 0; i <= 5; i++)
        {
            int y = plot.Top + plot.Height * i / 5;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            int x = plot.Left + plot.Width * i / 5;
            g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
        }
        g.DrawRectangle(borderPen, plot);

        DateTime end = _chkAutoPan.Checked ? DateTime.Now : DateTime.Now.AddSeconds(-_panOffsetSeconds);
        DateTime start = end.AddSeconds(-_windowSeconds);

        var visible = _series.Where(s => s.Visible && s.Points.Count > 0).ToList();
        if (visible.Count == 0)
        {
            g.DrawString("Link a cell from any Data Window (Right-Click -> Add to Real-Time Chart)", Font, textBrush, plot.Left + 12, plot.Top + 12);
            return;
        }

        DrawAxisGroup(g, plot, visible.Where(s => !s.RightAxis).ToList(), start, end, isRight: false, textBrush);
        DrawAxisGroup(g, plot, visible.Where(s => s.RightAxis).ToList(), start, end, isRight: true, textBrush);

        // X axis labels
        g.DrawString(start.ToString("HH:mm:ss"), Font, textBrush, plot.Left, plot.Bottom + 5);
        g.DrawString(end.ToString("HH:mm:ss"), Font, textBrush, plot.Right - 55, plot.Bottom + 5);
    }

    private void DrawAxisGroup(Graphics g, Rectangle plot, List<ChartSeries> group, DateTime start, DateTime end, bool isRight, Brush textBrush)
    {
        if (group.Count == 0) return;
        double min = double.MaxValue, max = double.MinValue;
        foreach (var s in group)
        {
            foreach (var (t, v) in s.Points)
            {
                if (t < start || t > end) continue;
                double val = v + s.Offset;
                if (val < min) min = val;
                if (val > max) max = val;
            }
        }
        if (min == double.MaxValue) { min = 0; max = 100; }
        if (Math.Abs(max - min) < 1e-9) { min -= 1; max += 1; }
        double pad = (max - min) * 0.08;
        min -= pad; max += pad;

        for (int i = 0; i <= 5; i++)
        {
            double val = max - (max - min) * i / 5.0;
            int y = plot.Top + plot.Height * i / 5 - 7;
            g.DrawString(val.ToString("G5", CultureInfo.InvariantCulture), Font, textBrush, isRight ? plot.Right + 4 : 4, y);
        }

        double totalSec = Math.Max(0.1, (end - start).TotalSeconds);
        foreach (var s in group)
        {
            var pts = new List<PointF>();
            foreach (var (t, v) in s.Points)
            {
                if (t < start || t > end) continue;
                float x = plot.Left + (float)((t - start).TotalSeconds / totalSec * plot.Width);
                float y = plot.Bottom - (float)(((v + s.Offset) - min) / (max - min) * plot.Height);
                pts.Add(new PointF(x, Math.Clamp(y, plot.Top, plot.Bottom)));
            }
            if (pts.Count >= 2)
            {
                using var pen = new Pen(s.Color, 1.8f);
                g.DrawLines(pen, pts.ToArray());
            }
        }
    }

    private void ExportCsv()
    {
        using var sfd = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "chart-data.csv" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("Series,Timestamp,Value");
        foreach (var s in _series)
            foreach (var (t, v) in s.Points)
                sb.AppendLine($"\"{s.Title}\",{t:O},{v.ToString(CultureInfo.InvariantCulture)}");
        File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
    }

    private void ExportPng()
    {
        using var sfd = new SaveFileDialog { Filter = "PNG Image|*.png", FileName = "chart.png" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        using var bmp = new Bitmap(_canvas.Width, _canvas.Height);
        _canvas.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
        bmp.Save(sfd.FileName, ImageFormat.Png);
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel() => DoubleBuffered = true;
    }
}
