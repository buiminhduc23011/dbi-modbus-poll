namespace DBI.ModbusPoll.App;

public partial class Form1 : Form
{
    public Form1()
    {
        InitializeComponent();
        Text = "DBI Modbus Poll";
        IsMdiContainer = true;
        WindowState = FormWindowState.Maximized;

        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&File");
        var create = new ToolStripMenuItem("&New", null, (_, _) => OpenWindow()) { ShortcutKeys = Keys.Control | Keys.N };
        var close = new ToolStripMenuItem("&Close", null, (_, _) => ActiveMdiChild?.Close());
        file.DropDownItems.AddRange([create, close]);
        var window = new ToolStripMenuItem("&Window");
        window.DropDownItems.Add("Cascade", null, (_, _) => LayoutMdi(MdiLayout.Cascade));
        window.DropDownItems.Add("Tile horizontal", null, (_, _) => LayoutMdi(MdiLayout.TileHorizontal));
        menu.Items.AddRange([file, window]);
        MainMenuStrip = menu;
        var toolbar = new ToolStrip();
        toolbar.Items.Add("New", null, (_, _) => OpenWindow());
        var status = new StatusStrip();
        status.Items.Add(new ToolStripStatusLabel("Disconnected"));
        Controls.Add(status);
        Controls.Add(toolbar);
        Controls.Add(menu);
    }

    private void OpenWindow() => new Form { MdiParent = this, Text = "Data window" }.Show();
}
