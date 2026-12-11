using System.Net;
using System.Net.Sockets;
using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Tests;

public sealed class ConnectionFailureTests
{
    // Reserve the port without listening so another test cannot claim it.
    private static Socket ReserveClosedPort()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return socket;
    }

    private static ConnectionProfile Profile(Socket socket, bool autoReconnect) => new()
    {
        Port = ((IPEndPoint)socket.LocalEndPoint!).Port,
        AutoReconnect = autoReconnect,
        ConnectTimeoutMs = 500
    };

    [Fact]
    public async Task InitialFailureWithoutReconnectThrowsAndRemovesSession()
    {
        using var socket = ReserveClosedPort();
        var profile = Profile(socket, false);
        await using var manager = new ConnectionManager();
        await Assert.ThrowsAnyAsync<Exception>(() => manager.ConnectAsync(profile));
        Assert.Null(manager.GetSession(profile.Id));
    }

    [Fact]
    public async Task InitialFailureWithReconnectRetainsErrorUntilDisposal()
    {
        using var socket = ReserveClosedPort();
        var profile = Profile(socket, true);
        var manager = new ConnectionManager();
        try
        {
            Assert.False(await manager.ConnectAsync(profile));
            var session = Assert.IsType<ModbusSession>(manager.GetSession(profile.Id));
            Assert.Equal(ConnectionState.Error, session.State);
            Assert.False(string.IsNullOrWhiteSpace(manager.GetLastConnectError(profile.Id)?.Message));
        }
        finally { await manager.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)); }
        Assert.Null(manager.GetSession(profile.Id));
    }

    [Fact]
    public async Task SuccessfulConnectReadsAndWritesHoldingRegister()
    {
        await using var slave = new ModbusSlaveServer();
        slave.Start(0, ModbusTransportType.Tcp, IPAddress.Loopback);
        var profile = new ConnectionProfile { Port = slave.ListeningPort };
        await using var manager = new ConnectionManager();
        Assert.True(await manager.ConnectAsync(profile));
        var session = Assert.IsType<ModbusSession>(manager.GetSession(profile.Id));
        Assert.Equal(ConnectionState.Connected, session.State);
        Assert.Null(manager.GetLastConnectError(profile.Id));
        await session.WriteSingleRegisterAsync(1, 5, 1234);
        Assert.Equal((ushort)1234, Assert.Single(await session.ReadHoldingRegistersAsync(1, 5, 1)));
    }
}
