using System.Net;
using System.Net.Sockets;
using DBI.Drivers.Modbus.TCP;
using DBI.Drivers.Modbus.Exceptions;
using DBI.Drivers.Modbus.Comm;

namespace DBI.ModbusPoll.Tests;

public class TcpValidationTests
{
    [Fact]
    public async Task ConfiguredTimeoutDisconnectsLink()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            var request = new byte[12];
            await client.GetStream().ReadExactlyAsync(request);
            await Task.Delay(500);
        });
        try
        {
            using var master = new ModbusTCPMaster("localhost", port, new ModbusConnectionOptions { ResponseTimeoutMs = 100 });
            master.Connect();
            Assert.ThrowsAny<IOException>(() => master.ReadHoldingRegisters(1, 0, 1));
            Assert.False(master.IsConnected);
            await server;
        }
        finally { listener.Stop(); }
    }

    [Fact]
    public async Task ReadsDeviceIdentificationAndEmitsTraffic()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            byte[] request = new byte[11];
            await stream.ReadExactlyAsync(request);
            Assert.Equal(new byte[] { 0x2b, 0x0e, 1, 0 }, request[7..]);
            byte[] response = [request[0], request[1], 0, 0, 0, 12, 1, 0x2b, 0x0e, 1, 1, 0, 0, 1, 0, 2, (byte)'D', (byte)'B'];
            await stream.WriteAsync(response);
        });
        try
        {
            using var master = new ModbusTCPMaster("127.0.0.1", port);
            var events = new List<bool>();
            master.Traffic += (_, e) => events.Add(e.IsTransmit);
            master.Connect();
            var pdu = master.ReadDeviceIdentification(1, 1);
            Assert.Equal(new byte[] { 0x2b, 0x0e, 1, 1, 0, 0, 1, 0, 2, (byte)'D', (byte)'B' }, pdu);
            Assert.Equal(new[] { true, false }, events);
            await server;
        }
        finally { listener.Stop(); }
    }

    [Fact]
    public async Task ExceptionResponsePreservesCodeAndConnection()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            byte[] request = new byte[12];
            await stream.ReadExactlyAsync(request);
            byte[] response = [request[0], request[1], 0, 0, 0, 3, 1, 0x83, 0x0b];
            await stream.WriteAsync(response);
            await stream.ReadExactlyAsync(request);
            response = [request[0], request[1], 0, 0, 0, 5, 1, 3, 2, 0, 42];
            await stream.WriteAsync(response.AsMemory(0, 3));
            await Task.Delay(20);
            await stream.WriteAsync(response.AsMemory(3));
        });
        try
        {
            using var master = new ModbusTCPMaster("127.0.0.1", port);
            master.Connect();
            var error = Assert.Throws<ModbusProtocolException>(() => master.ReadHoldingRegisters(1, 0, 1));
            Assert.Equal(0x0b, error.ExceptionCode);
            Assert.Equal(new ushort[] { 42 }, master.ReadHoldingRegisters(1, 0, 1));
            await server;
        }
        finally { listener.Stop(); }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 126)]
    [InlineData(65535, 2)]
    [InlineData(65536, 1)]
    public void RejectsInvalidRegisterRangesBeforeIo(uint address, ushort count)
    {
        using var master = new ModbusTCPMaster("127.0.0.1");
        Assert.Throws<ArgumentOutOfRangeException>(() => master.ReadHoldingRegisters(1, address, count));
    }

    [Fact]
    public async Task CliReadsTenRegistersFromTcpPeer()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            byte[] request = new byte[12];
            await stream.ReadExactlyAsync(request);
            Assert.Equal(new byte[] { 1, 3, 0, 0, 0, 10 }, request[6..]);
            byte[] response = new byte[29];
            response[0] = request[0]; response[1] = request[1]; response[5] = 23;
            response[6] = 1; response[7] = 3; response[8] = 20;
            for (int i = 0; i < 10; i++) response[10 + i * 2] = (byte)(i + 1);
            await stream.WriteAsync(response);
        });
        try
        {
            string configuration = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!.Name;
            var cli = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, $"../../../../DBI.ModbusPoll.Cli/bin/{configuration}/net8.0/DBI.ModbusPoll.Cli.dll"));
            var start = new System.Diagnostics.ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in new[] { cli, "tcp", "read", "127.0.0.1", port.ToString(), "1", "0", "10" }) start.ArgumentList.Add(arg);
            using var process = System.Diagnostics.Process.Start(start)!;
            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, error);
            Assert.Equal("1 2 3 4 5 6 7 8 9 10", output.Trim());
            await server;
        }
        finally { listener.Stop(); }
    }
    [Theory]
    [InlineData(2, 3, 2, 0)]
    [InlineData(1, 4, 2, 0)]
    [InlineData(1, 3, 1, 0)]
    [InlineData(1, 3, 2, 1)]
    public async Task RejectsInvalidResponse(byte unit, byte function, byte count, byte tidOffset)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var socket = await listener.AcceptTcpClientAsync();
            using var stream = socket.GetStream();
            var request = new byte[12];
            await stream.ReadExactlyAsync(request);
            byte[] response = [request[0], (byte)(request[1] + tidOffset), 0, 0, 0, 5, unit, function, count, 0x12, 0x34];
            await stream.WriteAsync(response);
        });
        try
        {
            using var master = new ModbusTCPMaster("127.0.0.1", port);
            master.Connect();
            Assert.Throws<ModbusInvalidResponseException>(() => master.ReadHoldingRegisters(1, 0, 1));
            await server;
        }
        finally { listener.Stop(); }
    }
}
