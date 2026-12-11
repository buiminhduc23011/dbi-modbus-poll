using System.Collections.Concurrent;

namespace DBI.ModbusPoll.Core;

public sealed class ConnectionManager : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, ConnectionSupervisor> _links = new();
    private readonly SemaphoreSlim _lifecycle = new(1);
    private bool _disposed;

    public IReadOnlyList<ModbusSession> Sessions => _links.Values.Select(s => s.Session).ToArray();
    public ModbusSession? GetSession(string id) => _links.TryGetValue(id, out var link) ? link.Session : null;
    public Exception? GetLastConnectError(string id) => _links.TryGetValue(id, out var link) ? link.LastConnectError : null;
    public event EventHandler<ConnectionState>? StateChanged;
    public event EventHandler<ModbusTrafficRecord>? Traffic;

    public async Task<bool> ConnectAsync(ConnectionProfile profile, CancellationToken ct = default)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await RemoveAsync(profile.Id).ConfigureAwait(false);
            var session = new ModbusSession(profile.Clone());
            session.StateChanged += (sender, state) => StateChanged?.Invoke(sender, state);
            session.Traffic += (sender, record) => Traffic?.Invoke(sender, record);
            var supervisor = new ConnectionSupervisor(session) { AutoReconnect = profile.AutoReconnect };
            _links[profile.Id] = supervisor;
            try { return await supervisor.ConnectAndMonitorAsync(ct).ConfigureAwait(false); }
            catch
            {
                await RemoveAsync(profile.Id).ConfigureAwait(false);
                throw;
            }
        }
        finally { _lifecycle.Release(); }
    }

    public async Task DisconnectAsync(string id, CancellationToken ct = default)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try { await RemoveAsync(id).ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    private async Task RemoveAsync(string id)
    {
        if (!_links.TryRemove(id, out var supervisor)) return;
        await supervisor.DisposeAsync().ConfigureAwait(false);
        await supervisor.Session.DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            _disposed = true;
            foreach (string id in _links.Keys) await RemoveAsync(id).ConfigureAwait(false);
        }
        finally { _lifecycle.Release(); }
    }
}
