namespace DBI.ModbusPoll.App;

internal static class DialogLayout
{
    public static void Attach(Form dialog, TableLayoutPanel fields, FlowLayoutPanel buttons)
    {
        fields.Dock = DockStyle.Top;
        fields.AutoSize = true;
        fields.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        viewport.Controls.Add(fields);

        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8, 2, 8, 6);
        foreach (Button button in buttons.Controls.OfType<Button>())
            button.AutoSize = true;

        dialog.Controls.Add(viewport);
        dialog.Controls.Add(buttons);
        dialog.Load += (_, _) =>
        {
            var area = Screen.FromControl(dialog.Owner ?? dialog).WorkingArea;
            int preferredWidth = fields.GetPreferredSize(Size.Empty).Width;
            fields.MinimumSize = new Size(preferredWidth, 0);
            int frameWidth = dialog.Width - dialog.ClientSize.Width;
            dialog.Width = Math.Min(area.Width, Math.Max(dialog.Width, preferredWidth + frameWidth));
            int height = fields.GetPreferredSize(new Size(dialog.ClientSize.Width, 0)).Height
                + buttons.Height + dialog.Height - dialog.ClientSize.Height;
            dialog.Height = Math.Min(height, area.Height);
        };
    }
}
