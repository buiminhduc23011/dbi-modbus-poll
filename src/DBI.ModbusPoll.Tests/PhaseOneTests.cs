using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DBI.Drivers.Modbus.ASCII;
using DBI.Drivers.Modbus.Comm;
using DBI.Drivers.Modbus.RTU;
using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class PhaseOneTests
{
    [Fact]
    public async Task RestoredBlocksPollTheirOwnSlave()
    {
        await using var a = new ModbusSlaveServer();
        await using var b = new ModbusSlaveServer();
        a.Start(0, ModbusTransportType.Tcp, IPAddress.Loopback);
        b.Start(0, ModbusTransportType.Tcp, IPAddress.Loopback);
        a.Store.SetHoldingRegister(0, 123);
        b.Store.SetHoldingRegister(0, 456);
        var profiles = new[] { a, b }.Select(s => new ConnectionProfile { Port = s.ListeningPort }).ToList();
        var path = Path.GetTempFileName();
        try
        {
            WorkspaceService.SaveWorkspace(path, new WorkspaceDocument
            {
                Connections = profiles,
                Blocks = profiles.Select(p => new PollBlock { ConnectionId = p.Id, ScanRateMs = 0, Quantity = 1 }).ToList()
            });
            var ws = WorkspaceService.LoadWorkspace(path);
            await using var manager = new ConnectionManager();
            await using var scheduler = new PollScheduler();
            await Task.WhenAll(ws.Connections.Select(p => manager.ConnectAsync(p)));
            foreach (var block in ws.Blocks) scheduler.RegisterOrUpdate(block, () => manager.GetSession(block.ConnectionId));
            var samples = await Task.WhenAll(ws.Blocks.Select(block => scheduler.PollOnceAsync(block.Id)));
            Assert.Equal(new ushort[] { 123, 456 }, samples.Select(s => s!.Registers![0]));
            await manager.DisconnectAsync(profiles[0].Id);
            Assert.Single(manager.Sessions);
            Assert.Equal((ushort)456, (await scheduler.PollOnceAsync(ws.Blocks[1].Id))!.Registers![0]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task TcpBroadcastDoesNotRead()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        await using var session = new ModbusSession(new ConnectionProfile { Port = ((IPEndPoint)listener.LocalEndpoint).Port });
        await session.ConnectAsync();
        using var peer = await listener.AcceptTcpClientAsync();
        await session.WriteSingleRegisterAsync(0, 10, 123).WaitAsync(TimeSpan.FromMilliseconds(200));
        byte[] frame = new byte[12];
        await peer.GetStream().ReadExactlyAsync(frame);
        Assert.Equal(new byte[] { 0, 6, 0, 10, 0, 123 }, frame[6..]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeepAliveAppliedToConnectedSocket(bool enabled)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var adapter = new ModbusEthernetAdapter("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port,
            new ModbusConnectionOptions { KeepAlive = enabled });
        adapter.Connect();
        var field = typeof(ModbusEthernetAdapter).GetField("tcpClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var socket = Assert.IsType<TcpClient>(field!.GetValue(adapter)).Client;
        Assert.Equal(enabled, Convert.ToBoolean(socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SerialBroadcastAndRawFrames(bool ascii)
    {
        var profile = new ConnectionProfile { RemoveEcho = true, RtsToggle = true, RtsPreDelayMs = 7, RtsPostDelayMs = 9, InterFrameDelayMs = 0 };
        var opts = profile.ToDriverOptions();
        Assert.True(opts.RemoveEcho && opts.RtsEnable && opts.KeepAlive);
        Assert.Equal(7, opts.RtsPreDelayMs);
        Assert.Equal(9, opts.RtsPostDelayMs);
        using var adapter = new ScriptedAdapter();
        using var transport = new UnifiedMasterTransportSession(ascii ? new ModbusASCIIMaster(adapter, opts) : new ModbusRTUMaster(adapter, opts));
        byte[] Frame(byte[] payload) => ascii ? Encoding.ASCII.GetBytes(ModbusCrcAndLrc.BuildAsciiFrame(payload)) : ModbusCrcAndLrc.AppendCrc16(payload);
        transport.WriteSingleRegister(0, 10, 123);
        Assert.Equal(Frame([0, 6, 0, 10, 0, 123]), adapter.Sent);
        Assert.Equal(0, adapter.Reads);
        Assert.Equal(new[] { true, false }, adapter.Rts);
        foreach (var (request, reply) in new (byte[], byte[])[]
        {
            ([8, 0, 0, 0, 2], [8, 0, 0, 0, 2]), ([11], [11, 0, 0, 0, 1]),
            ([17], [17, 2, 1, 255]), ([22, 0, 0, 0, 1, 0, 2], [22, 0, 0, 0, 1, 0, 2]),
            ([23, 0, 0, 0, 1, 0, 0, 0, 1, 2, 0, 2], [23, 2, 0, 2]),
            ([43, 14, 1, 0], [43, 14, 1, 1, 0, 0, 1, 0, 1, 65])
        })
        {
            adapter.Reply = Frame([1, .. reply]);
            Assert.Equal(reply, transport.TransactPdu(1, request));
            Assert.Equal(Frame([1, .. request]), adapter.Sent);
            Assert.Equal(adapter.Reply, transport.TransactRaw(adapter.Sent));
        }
    }

    private sealed class ScriptedAdapter() : ModbusSerialPortAdapter(new SerialPort())
    {
        public byte[] Sent { get; private set; } = [];
        public byte[] Reply { get; set; } = [];
        public int Reads { get; private set; }
        private readonly Queue<byte> _echo = new();
        public List<bool> Rts { get; } = [];
        protected override void SetRts(bool enabled) => Rts.Add(enabled);
        protected override void DrainOutput() { }
        protected override int ReadEchoByte() => _echo.Dequeue();
        protected override void SendBytes(byte[] data, int offset, int size)
        {
            Sent = data.AsSpan(offset, size).ToArray();
            _echo.Clear();
            foreach (byte b in Sent) _echo.Enqueue(b);
        }
        public override byte[] ReadDelimitedRtu(int timeoutMs) { Reads++; return Reply; }
        public override string ReadLine() { Reads++; return Encoding.ASCII.GetString(Reply).TrimEnd('\n'); }
    }
}
