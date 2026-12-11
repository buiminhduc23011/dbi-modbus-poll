using System.IO.Ports;
using System.Runtime.InteropServices;
using DBI.ModbusPoll.App;
using DBI.ModbusPoll.Core;

[assembly: Guid("66EE86CF-A40B-417B-8012-D96B2B6C0A03")]

namespace DBI.ModbusPoll.Automation;

[ComVisible(true), Guid("02CB75BA-DF13-4849-A199-7AE82AA78047"), ProgId("DBIModbusPoll.Application")]
[ClassInterface(ClassInterfaceType.None), ComDefaultInterface(typeof(IPollApplication))]
public sealed class Application : IPollApplication
{
    private ConnectionProfile _profile = new() { AutoReconnect = false };
    private readonly ConnectionManager _links = new();
    private readonly List<Document> _documents = [];
    private TrafficMonitorForm? _traffic;
    private WorkspaceDocument _workspace = new();
    internal static Application? Current { get; private set; }
    internal ModbusSession Session(string id) => _links.GetSession(id) ?? throw new InvalidOperationException("Open the connection first.");
    internal string ProfileId => _profile.Id;

    public Application()
    {
        Current = this;
        _links.Traffic += (_, record) => _traffic?.AppendRecord(record);
    }
    public string Connection { get => _profile.Transport.ToString(); set => _profile.Transport = Enum.Parse<ModbusTransportType>(value, true); }
    public string Mode { get => Connection; set => Connection = value; }
    public string IPAddress { get => _profile.Host; set => _profile.Host = value; }
    public int ServerPort { get => _profile.Port; set => _profile.Port = value; }
    public int ConnectTimeout { get => _profile.ConnectTimeoutMs; set => _profile.ConnectTimeoutMs = value; }
    public int ResponseTimeout { get => _profile.ResponseTimeoutMs; set => _profile.ResponseTimeoutMs = value; }
    public int DelayBetweenPolls { get => _profile.InterFrameDelayMs; set => _profile.InterFrameDelayMs = value; }
    public string SerialPort { get => _profile.PortName; set => _profile.PortName = value; }
    public int BaudRate { get => _profile.BaudRate; set => _profile.BaudRate = value; }
    public int DataBits { get => _profile.DataBits; set => _profile.DataBits = value; }
    public string Parity { get => _profile.Parity.ToString(); set => _profile.Parity = Enum.Parse<Parity>(value, true); }
    public string StopBits { get => _profile.StopBits.ToString(); set => _profile.StopBits = Enum.Parse<StopBits>(value, true); }
    public void OpenConnection() => _links.ConnectAsync(_profile).GetAwaiter().GetResult();
    public void CloseConnection() => _links.DisconnectAsync(_profile.Id).GetAwaiter().GetResult();
    public IPollDocument NewDocument() => new Document(this, new PollBlock { ConnectionId = ProfileId });
    public IPollDocument GetDocument(int index) => _documents[index];
    internal void Attach(Document doc) => _documents.Add(doc);

    public void ShowCommunicationTraffic() => Desktop.Run(() =>
    {
        if (_traffic is null || _traffic.IsDisposed) _traffic = new TrafficMonitorForm();
        _traffic.Show();
    });
    public void CloseCommunicationTraffic() => Desktop.Run(() => { _traffic?.Close(); _traffic = null; });

    public void SaveWorkspace(string path)
    {
        _workspace.Connections.RemoveAll(p => p.Id == ProfileId);
        _workspace.Connections.Insert(0, _profile);
        _workspace.Blocks = _documents.Select(d => d.Block.Clone()).ToList();
        WorkspaceService.SaveWorkspace(path, _workspace);
    }
    public void OpenWorkspace(string path)
    {
        var restored = WorkspaceService.LoadWorkspace(path);
        foreach (var link in _links.Sessions) _links.DisconnectAsync(link.Profile!.Id).GetAwaiter().GetResult();
        foreach (var doc in _documents) doc.CloseWindow();
        _documents.Clear();
        _workspace = restored;
        _profile = restored.Connections.FirstOrDefault() ?? new() { AutoReconnect = false };
        foreach (var block in restored.Blocks) _ = new Document(this, block);
    }
    public void SelectConnection(int index) => _profile = _workspace.Connections[index];
}

internal static class Desktop
{
    private static readonly Lazy<Control> Dispatcher = new(() =>
    {
        var ready = new TaskCompletionSource<Control>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            using var control = new Control();
            _ = control.Handle;
            ready.SetResult(control);
            System.Windows.Forms.Application.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    });
    internal static void Run(Action action) => Dispatcher.Value.Invoke(action);
}
