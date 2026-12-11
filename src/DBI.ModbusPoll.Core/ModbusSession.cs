using DBI.Drivers.Modbus.Comm;

namespace DBI.ModbusPoll.Core;

public sealed class ModbusSession : IAsyncDisposable
{
    private readonly IUnifiedModbusMaster master;
    private readonly LinkWorker worker = new();

    public ModbusSession(IUnifiedModbusMaster master) => this.master = master ?? throw new ArgumentNullException(nameof(master));
    public Task ConnectAsync() => worker.EnqueueAsync(() => { master.Connect(); return true; }, true);
    public Task<ushort[]> ReadHoldingRegistersAsync(byte unit, uint address, ushort count, bool once = false)
        => worker.EnqueueAsync(() => master.ReadHoldingRegisters(unit, address, count), once);
    public Task WriteSingleRegisterAsync(byte unit, uint address, ushort value)
        => worker.EnqueueAsync(() => { master.WriteSingleRegister(unit, address, value); return true; }, true);

    public async ValueTask DisposeAsync()
    {
        await worker.EnqueueAsync(() => { master.Disconnect(); return true; });
        await worker.DisposeAsync();
        if (master is IDisposable disposable) disposable.Dispose();
    }
}
