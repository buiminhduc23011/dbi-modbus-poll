using System.Runtime.InteropServices;
using System.Text;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.App;

internal sealed class AboutDialog : Form
{
    private readonly string _summary;

    public AboutDialog(Icon? appIcon = null)
    {
        Text = $"About {AppInfo.ProductName}";
        Icon = appIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 380);

        _summary = BuildSummary();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 3
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        layout.Controls.Add(BuildHeader(appIcon), 0, 0);

        var details = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SystemColors.Window,
            Font = new Font("Consolas", 9.5f),
            Text = _summary
        };
        layout.Controls.Add(details, 0, 1);

        var link = new LinkLabel
        {
            Text = AppInfo.WebsiteUrl,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            LinkColor = Color.FromArgb(37, 99, 235),
            ActiveLinkColor = Color.FromArgb(29, 78, 216),
            Padding = new Padding(2, 4, 0, 0)
        };
        link.LinkClicked += (_, _) => AppInfo.OpenWebsite();
        layout.Controls.Add(link, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(12, 8, 12, 10)
        };

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(88, 28) };
        var website = new Button { Text = "DBI Website", AutoSize = true, MinimumSize = new Size(100, 28) };
        var copy = new Button { Text = "Copy info", AutoSize = true, MinimumSize = new Size(90, 28) };
        website.Click += (_, _) => AppInfo.OpenWebsite();
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(_summary); } catch (ExternalException) { }
        };

        buttons.Controls.AddRange([ok, website, copy]);
        AcceptButton = ok;
        CancelButton = ok;

        Controls.Add(layout);
        Controls.Add(buttons);
    }

    private static Control BuildHeader(Icon? appIcon)
    {
        var header = new Panel { Dock = DockStyle.Fill };

        var picture = new PictureBox
        {
            Bounds = new Rectangle(0, 0, 64, 64),
            SizeMode = PictureBoxSizeMode.StretchImage,
            Image = appIcon?.ToBitmap()
        };
        header.Controls.Add(picture);

        header.Controls.Add(new Label
        {
            Text = AppInfo.ProductName,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(80, 0)
        });
        header.Controls.Add(new Label
        {
            Text = "Modbus master diagnostic workstation",
            ForeColor = SystemColors.GrayText,
            AutoSize = true,
            Location = new Point(82, 34)
        });
        header.Controls.Add(new Label
        {
            Text = $"Version {AppInfo.Version}  •  {AppInfo.WebsiteDisplay}",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(82, 56)
        });

        return header;
    }

    private static string BuildSummary()
    {
        var text = new StringBuilder();
        text.AppendLine($"{AppInfo.ProductName} {AppInfo.VersionLabel}");
        text.AppendLine("Part of the Data Bridge Industrial (DBI) software ecosystem.");
        text.AppendLine();
        text.AppendLine($"Version         : {AppInfo.Version}");
        text.AppendLine($"Released        : {AppInfo.ReleaseDate}");
        text.AppendLine($"Company         : {AppInfo.Company}");
        text.AppendLine($"Runtime         : {AppInfo.RuntimeDescription}");
        text.AppendLine($"Operating system: {AppInfo.OperatingSystemDescription}");
        text.AppendLine($"Protocol engine : {AppInfo.ProtocolEngine} (MIT)");
        text.AppendLine($"Website         : {AppInfo.WebsiteUrl}");
        text.AppendLine();
        text.AppendLine("Copyright © 2026 DBI. All rights reserved.");
        return text.ToString();
    }
}
