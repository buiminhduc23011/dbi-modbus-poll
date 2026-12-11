namespace DBI.ModbusPoll.App;

internal sealed class ContextHelp : IMessageFilter
{
    private Form? _selecting;
    private Cursor? _previous;

    public bool PreFilterMessage(ref Message m)
    {
        const int keyDown = 0x100, leftDown = 0x201;
        if (m.Msg == keyDown && (Keys)m.WParam == Keys.F1)
        {
            var owner = Control.FromChildHandle(m.HWnd)?.FindForm() ?? Form.ActiveForm;
            if (owner is null) return false;
            Reset();
            if (Control.ModifierKeys.HasFlag(Keys.Shift))
            {
                _selecting = owner;
                _previous = owner.Cursor;
                owner.Cursor = Cursors.Help;
                owner.FormClosed += EndSelection;
            }
            else ShowTopic(owner.ActiveMdiChild ?? owner);
            return true;
        }
        if (_selecting is null) return false;
        if (m.Msg == keyDown && (Keys)m.WParam == Keys.Escape) { Reset(); return true; }
        if (m.Msg != leftDown) return false;
        var target = Control.FromChildHandle(m.HWnd) ?? _selecting;
        Reset();
        ShowTopic(target);
        return true;
    }

    private void EndSelection(object? sender, FormClosedEventArgs e) => Reset();
    private void Reset()
    {
        if (_selecting is null) return;
        _selecting.FormClosed -= EndSelection;
        if (!_selecting.IsDisposed) _selecting.Cursor = _previous;
        _selecting = null;
    }

    internal static void Attach(Form form)
    {
        form.HelpRequested += (_, e) =>
        {
            e.Handled = true;
            var point = form.PointToClient(e.MousePos);
            ShowTopic(form.GetChildAtPoint(point) ?? form.ActiveControl ?? form);
        };
    }

    internal static void ShowTopic(Control target)
    {
        var form = target.FindForm();
        var (title, text) = form switch
        {
            ConnectionDialog => ("Connection", "Choose the transport and endpoint. For RS-485, set baud, parity and stop bits to match the slave. Enable Remove Echo only for adapters that echo transmitted bytes. Use Add Connection for a second independent link."),
            ReadWriteDefinitionDialog => ("Read/write definition", "Choose the slave, function, starting address and quantity. Scan rate is in milliseconds. Set it to zero for manual polling with F6."),
            WriteDialog => ("Write values", "Review the unit and starting address before sending. Enter one value per selected address. Contiguous values are written in one FC15 or FC16 transaction. A broadcast is unconfirmed."),
            LogSetupDialog => ("Logging", "Choose the destination file. Text logs can record changes or fixed intervals. Excel writes a live workbook about every five seconds. Stop logging with Alt+O."),
            ChartForm => ("Real-time chart", "Right-click a data cell to link it to a series. Select the legend entry and open Series settings to change its title, color, axis or offset. Scroll to zoom and drag with the right button to pan."),
            ScanDialog => ("Scan", "Select a function and an inclusive address or slave range. Start the scan on the selected connection. Each result records whether the slave answered."),
            AboutDialog => ("About", "Shows the application version, .NET runtime, operating system, protocol engine and the DBI website (dbivn.com). Use Copy info to paste these details into a support request."),
            TestCenterForm => ("Test Center", "For a PDU, enter the unit byte followed by the function and data in hexadecimal. For an ADU, enter the complete wire frame or use the CRC/LRC option to append framing. Compare the transmitted and received bytes in the output."),
            DataWindowForm => ("Data window", "Press F8 to edit the polling definition or F6 to read once. Select consecutive values to write them together. Filter by name, address, quality or range. The right-click menu contains formats, columns, chart and paste actions."),
            _ => ("Workspace", "Press F3 to connect and Ctrl+N to add a data window. Each window keeps its connection. Open a window and press F1 for its help. Press Shift+F1 then click a control to see help for its dialog. Escape cancels help selection.")
        };
        string? label = target.AccessibleName;
        if (target is ButtonBase or GroupBox) label = target.Text;
        if (target.Parent is TableLayoutPanel layout)
        {
            var pos = layout.GetPositionFromControl(target);
            if (pos.Column > 0 && layout.GetControlFromPosition(pos.Column - 1, pos.Row) is Label field)
                label = field.Text.TrimEnd(':');
        }
        if (!string.IsNullOrWhiteSpace(label)) title += " - " + label;
        using var help = new Form { Text = "Help - " + title, ClientSize = new Size(490, 210), StartPosition = FormStartPosition.CenterParent };
        help.Controls.Add(new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = SystemColors.Window,
            BorderStyle = BorderStyle.None, Text = text, Font = SystemFonts.MessageBoxFont });
        help.Padding = new Padding(16);
        help.ShowDialog(form);
    }
}
