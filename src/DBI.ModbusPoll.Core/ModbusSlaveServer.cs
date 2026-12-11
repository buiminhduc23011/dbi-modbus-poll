using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DBI.ModbusPoll.Core;

/// <summary>Thread-safe Modbus register/coil data store for DBI Modbus Slave and automated testing.</summary>
public sealed class ModbusDataStore
{
    public bool[] Coils { get; } = new bool[65536];
    public bool[] DiscreteInputs { get; } = new bool[65536];
    public ushort[] HoldingRegisters { get; } = new ushort[65536];
    public ushort[] InputRegisters { get; } = new ushort[65536];

    private readonly object _gate = new();

    public byte? ForcedExceptionCode { get; set; }
    public int ArtificialDelayMs { get; set; }
    public string VendorName { get; set; } = "DBI";
    public string ProductCode { get; set; } = "DBI-MODBUS-SLAVE";
    public string FirmwareRevision { get; set; } = "1.0.0";
    public ushort CommEventCounter { get; private set; }

    public event EventHandler<string>? DataChanged;

    public void SetHoldingRegister(ushort address, ushort value)
    {
        lock (_gate) HoldingRegisters[address] = value;
        DataChanged?.Invoke(this, $"HR[{address}]={value}");
    }

    public void SetInputRegister(ushort address, ushort value)
    {
        lock (_gate) InputRegisters[address] = value;
        DataChanged?.Invoke(this, $"IR[{address}]={value}");
    }

    public void SetCoil(ushort address, bool value)
    {
        lock (_gate) Coils[address] = value;
        DataChanged?.Invoke(this, $"Coil[{address}]={value}");
    }

    public void SetDiscreteInput(ushort address, bool value)
    {
        lock (_gate) DiscreteInputs[address] = value;
        DataChanged?.Invoke(this, $"DI[{address}]={value}");
    }

    public void LoadMbs(ModbusSlaveExportDocument doc)
    {
        lock (_gate)
        {
            if (ModbusAddress.IsBitFunction(doc.Function))
            {
                var target = doc.Function == ModbusFunction.ReadDiscreteInputs ? DiscreteInputs : Coils;
                for (int i = 0; i < doc.Coils.Length && doc.StartAddress + i < 65536; i++)
                    target[doc.StartAddress + i] = doc.Coils[i];
            }
            else
            {
                var target = doc.Function == ModbusFunction.ReadInputRegisters ? InputRegisters : HoldingRegisters;
                for (int i = 0; i < doc.Registers.Length && doc.StartAddress + i < 65536; i++)
                    target[doc.StartAddress + i] = doc.Registers[i];
            }
        }
        DataChanged?.Invoke(this, "Loaded .mbs");
    }

    public byte[] HandlePdu(byte unitId, byte[] pdu)
    {
        if (pdu.Length == 0) return [0x80, 0x01];
        byte fc = pdu[0];

        if (ForcedExceptionCode.HasValue)
            return [(byte)(fc | 0x80), ForcedExceptionCode.Value];

        lock (_gate)
        {
            CommEventCounter++;
            return fc switch
            {
                0x01 => HandleReadBits(fc, Coils, pdu),
                0x02 => HandleReadBits(fc, DiscreteInputs, pdu),
                0x03 => HandleReadRegisters(fc, HoldingRegisters, pdu),
                0x04 => HandleReadRegisters(fc, InputRegisters, pdu),
                0x05 => HandleWriteSingleCoil(pdu),
                0x06 => HandleWriteSingleRegister(pdu),
                0x08 => pdu, // Echo diagnostics
                0x0B => [0x0B, 0x00, 0x00, (byte)(CommEventCounter >> 8), (byte)(CommEventCounter & 0xFF)],
                0x0F => HandleWriteMultipleCoils(pdu),
                0x10 => HandleWriteMultipleRegisters(pdu),
                0x11 => HandleReportServerId(),
                0x16 => HandleMaskWriteRegister(pdu),
                0x17 => HandleReadWriteMultipleRegisters(pdu),
                0x2B => HandleReadDeviceId(pdu),
                _ => [(byte)(fc | 0x80), 0x01]
            };
        }
    }

    private byte[] HandleReadBits(byte fc, bool[] source, byte[] pdu)
    {
        if (pdu.Length < 5) return [(byte)(fc | 0x80), 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort qty = (ushort)((pdu[3] << 8) | pdu[4]);
        if (qty is < 1 or > 2000) return [(byte)(fc | 0x80), 0x03];
        if (addr + qty > 65536) return [(byte)(fc | 0x80), 0x02];
        int bytes = (qty + 7) / 8;
        byte[] resp = new byte[2 + bytes];
        resp[0] = fc;
        resp[1] = (byte)bytes;
        for (int i = 0; i < qty; i++)
            if (source[addr + i]) resp[2 + i / 8] |= (byte)(1 << (i % 8));
        return resp;
    }

    private byte[] HandleReadRegisters(byte fc, ushort[] source, byte[] pdu)
    {
        if (pdu.Length < 5) return [(byte)(fc | 0x80), 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort qty = (ushort)((pdu[3] << 8) | pdu[4]);
        if (qty is < 1 or > 125) return [(byte)(fc | 0x80), 0x03];
        if (addr + qty > 65536) return [(byte)(fc | 0x80), 0x02];
        byte[] resp = new byte[2 + qty * 2];
        resp[0] = fc;
        resp[1] = (byte)(qty * 2);
        for (int i = 0; i < qty; i++)
        {
            resp[2 + 2 * i] = (byte)(source[addr + i] >> 8);
            resp[3 + 2 * i] = (byte)(source[addr + i] & 0xFF);
        }
        return resp;
    }

    private byte[] HandleWriteSingleCoil(byte[] pdu)
    {
        if (pdu.Length < 5) return [0x85, 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort raw = (ushort)((pdu[3] << 8) | pdu[4]);
        if (raw is not (0x0000 or 0xFF00)) return [0x85, 0x03];
        Coils[addr] = raw == 0xFF00;
        DataChanged?.Invoke(this, $"Coil[{addr}]={Coils[addr]}");
        return pdu[..5];
    }

    private byte[] HandleWriteSingleRegister(byte[] pdu)
    {
        if (pdu.Length < 5) return [0x86, 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort val = (ushort)((pdu[3] << 8) | pdu[4]);
        HoldingRegisters[addr] = val;
        DataChanged?.Invoke(this, $"HR[{addr}]={val}");
        return pdu[..5];
    }

    private byte[] HandleWriteMultipleCoils(byte[] pdu)
    {
        if (pdu.Length < 6) return [0x8F, 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort qty = (ushort)((pdu[3] << 8) | pdu[4]);
        byte bc = pdu[5];
        if (qty is < 1 or > 1968 || bc != (qty + 7) / 8 || pdu.Length < 6 + bc) return [0x8F, 0x03];
        if (addr + qty > 65536) return [0x8F, 0x02];
        for (int i = 0; i < qty; i++)
            Coils[addr + i] = (pdu[6 + i / 8] & (1 << (i % 8))) != 0;
        DataChanged?.Invoke(this, $"Coils[{addr}..{addr + qty - 1}]");
        return pdu[..5];
    }

    private byte[] HandleWriteMultipleRegisters(byte[] pdu)
    {
        if (pdu.Length < 6) return [0x90, 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort qty = (ushort)((pdu[3] << 8) | pdu[4]);
        byte bc = pdu[5];
        if (qty is < 1 or > 123 || bc != qty * 2 || pdu.Length < 6 + bc) return [0x90, 0x03];
        if (addr + qty > 65536) return [0x90, 0x02];
        for (int i = 0; i < qty; i++)
            HoldingRegisters[addr + i] = (ushort)((pdu[6 + 2 * i] << 8) | pdu[7 + 2 * i]);
        DataChanged?.Invoke(this, $"HR[{addr}..{addr + qty - 1}]");
        return pdu[..5];
    }

    private byte[] HandleReportServerId()
    {
        byte[] idBytes = Encoding.ASCII.GetBytes($"{VendorName} {ProductCode}");
        byte[] resp = new byte[2 + idBytes.Length + 1];
        resp[0] = 0x11;
        resp[1] = (byte)(idBytes.Length + 1);
        Buffer.BlockCopy(idBytes, 0, resp, 2, idBytes.Length);
        resp[^1] = 0xFF; // Run indicator ON
        return resp;
    }

    private byte[] HandleMaskWriteRegister(byte[] pdu)
    {
        if (pdu.Length < 7) return [0x96, 0x03];
        ushort addr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort andMask = (ushort)((pdu[3] << 8) | pdu[4]);
        ushort orMask = (ushort)((pdu[5] << 8) | pdu[6]);
        HoldingRegisters[addr] = (ushort)((HoldingRegisters[addr] & andMask) | (orMask & ~andMask));
        DataChanged?.Invoke(this, $"HR[{addr}]={HoldingRegisters[addr]}");
        return pdu[..7];
    }

    private byte[] HandleReadWriteMultipleRegisters(byte[] pdu)
    {
        if (pdu.Length < 10) return [0x97, 0x03];
        ushort readAddr = (ushort)((pdu[1] << 8) | pdu[2]);
        ushort readQty = (ushort)((pdu[3] << 8) | pdu[4]);
        ushort writeAddr = (ushort)((pdu[5] << 8) | pdu[6]);
        ushort writeQty = (ushort)((pdu[7] << 8) | pdu[8]);
        byte bc = pdu[9];
        if (readQty is < 1 or > 125 || writeQty is < 1 or > 121 || bc != writeQty * 2 || pdu.Length < 10 + bc)
            return [0x97, 0x03];
        if (readAddr + readQty > 65536 || writeAddr + writeQty > 65536) return [0x97, 0x02];
        for (int i = 0; i < writeQty; i++)
            HoldingRegisters[writeAddr + i] = (ushort)((pdu[10 + 2 * i] << 8) | pdu[11 + 2 * i]);
        byte[] resp = new byte[2 + readQty * 2];
        resp[0] = 0x17;
        resp[1] = (byte)(readQty * 2);
        for (int i = 0; i < readQty; i++)
        {
            resp[2 + 2 * i] = (byte)(HoldingRegisters[readAddr + i] >> 8);
            resp[3 + 2 * i] = (byte)(HoldingRegisters[readAddr + i] & 0xFF);
        }
        DataChanged?.Invoke(this, $"RW HR[{writeAddr}]");
        return resp;
    }

    private byte[] HandleReadDeviceId(byte[] pdu)
    {
        if (pdu.Length < 4 || pdu[1] != 0x0E) return [0xAB, 0x01];
        byte code = pdu[2];
        byte[][] objects =
        [
            Encoding.ASCII.GetBytes(VendorName),
            Encoding.ASCII.GetBytes(ProductCode),
            Encoding.ASCII.GetBytes(FirmwareRevision)
        ];
        using var ms = new MemoryStream();
        ms.Write([0x2B, 0x0E, code, 0x01, 0x00, 0x00, (byte)objects.Length]);
        for (byte i = 0; i < objects.Length; i++)
        {
            ms.WriteByte(i);
            ms.WriteByte((byte)objects[i].Length);
            ms.Write(objects[i]);
        }
        return ms.ToArray();
    }
}

/// <summary>Modbus TCP / UDP / RTU-over-TCP Slave Server for DBI Modbus Slave companion app and tests.</summary>
public sealed class ModbusSlaveServer : IAsyncDisposable
{
    private TcpListener? _tcpListener;
    private UdpClient? _udpClient;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private readonly ConcurrentBag<Task> _clientTasks = [];

    public ModbusDataStore Store { get; } = new();
    public HashSet<byte> AllowedUnitIds { get; } = []; // Empty = accept all unit IDs
    public int ListeningPort { get; private set; }
    public bool IsRunning { get; private set; }
    public ModbusTransportType Mode { get; private set; } = ModbusTransportType.Tcp;

    public event EventHandler<ModbusTrafficRecord>? Traffic;

    public void Start(int port = 502, ModbusTransportType mode = ModbusTransportType.Tcp, IPAddress? bindAddress = null)
    {
        if (IsRunning) Stop();
        Mode = mode;
        _cts = new CancellationTokenSource();
        var ip = bindAddress ?? IPAddress.Any;

        if (mode == ModbusTransportType.Udp)
        {
            _udpClient = new UdpClient(new IPEndPoint(ip, port));
            ListeningPort = ((IPEndPoint)_udpClient.Client.LocalEndPoint!).Port;
            IsRunning = true;
            _acceptTask = Task.Run(() => RunUdpLoopAsync(_cts.Token), _cts.Token);
        }
        else
        {
            _tcpListener = new TcpListener(ip, port);
            _tcpListener.Start();
            ListeningPort = ((IPEndPoint)_tcpListener.LocalEndpoint).Port;
            IsRunning = true;
            _acceptTask = Task.Run(() => RunTcpAcceptLoopAsync(_cts.Token), _cts.Token);
        }
    }

    public void Stop()
    {
        IsRunning = false;
        try { _cts?.Cancel(); } catch { }
        try { _tcpListener?.Stop(); } catch { }
        try { _udpClient?.Dispose(); } catch { }
        _tcpListener = null;
        _udpClient = null;
    }

    private async Task RunTcpAcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _tcpListener is not null)
        {
            try
            {
                var client = await _tcpListener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                _clientTasks.Add(Task.Run(() => HandleTcpClientAsync(client, ct), ct));
            }
            catch { break; }
        }
    }

    private async Task HandleTcpClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        await using (var stream = client.GetStream())
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    if (Mode == ModbusTransportType.RtuOverTcp)
                    {
                        byte[] buf = new byte[260];
                        int n = await stream.ReadAsync(buf, ct).ConfigureAwait(false);
                        if (n <= 0) break;
                        byte[] req = buf[..n];
                        Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, false, req, "Slave-RTU/TCP", TimeSpan.Zero));
                        if (!ModbusCrcAndLrc.VerifyCrc16(req)) continue;
                        byte unit = req[0];
                        if (AllowedUnitIds.Count > 0 && unit != 0 && !AllowedUnitIds.Contains(unit)) continue;
                        if (Store.ArtificialDelayMs > 0) await Task.Delay(Store.ArtificialDelayMs, ct).ConfigureAwait(false);
                        byte[] respPdu = Store.HandlePdu(unit, req[1..^2]);
                        if (unit == 0) continue; // Broadcast
                        byte[] respAdu = ModbusCrcAndLrc.AppendCrc16([unit, .. respPdu]);
                        Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, true, respAdu, "Slave-RTU/TCP", TimeSpan.Zero));
                        await stream.WriteAsync(respAdu, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        byte[] hdr = new byte[6];
                        if (!await ReadExactAsync(stream, hdr, ct).ConfigureAwait(false)) break;
                        int len = (hdr[4] << 8) | hdr[5];
                        if (len < 2 || len > 254) break;
                        byte[] body = new byte[len];
                        if (!await ReadExactAsync(stream, body, ct).ConfigureAwait(false)) break;

                        byte[] fullReq = [.. hdr, .. body];
                        Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, false, fullReq, "Slave-TCP", TimeSpan.Zero));

                        byte unit = body[0];
                        if (AllowedUnitIds.Count > 0 && unit != 0 && !AllowedUnitIds.Contains(unit)) continue;
                        if (Store.ArtificialDelayMs > 0) await Task.Delay(Store.ArtificialDelayMs, ct).ConfigureAwait(false);

                        byte[] respPdu = Store.HandlePdu(unit, body[1..]);
                        if (unit == 0) continue; // Broadcast

                        int respLen = respPdu.Length + 1;
                        byte[] resp = new byte[7 + respPdu.Length];
                        resp[0] = hdr[0];
                        resp[1] = hdr[1];
                        resp[4] = (byte)(respLen >> 8);
                        resp[5] = (byte)(respLen & 0xFF);
                        resp[6] = unit;
                        Buffer.BlockCopy(respPdu, 0, resp, 7, respPdu.Length);

                        Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, true, resp, "Slave-TCP", TimeSpan.Zero));
                        await stream.WriteAsync(resp, ct).ConfigureAwait(false);
                    }
                }
            }
            catch { }
        }
    }

    private async Task RunUdpLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _udpClient is not null)
        {
            try
            {
                var result = await _udpClient.ReceiveAsync(ct).ConfigureAwait(false);
                byte[] req = result.Buffer;
                Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, false, req, "Slave-UDP", TimeSpan.Zero));
                if (req.Length < 8) continue;
                byte unit = req[6];
                if (AllowedUnitIds.Count > 0 && unit != 0 && !AllowedUnitIds.Contains(unit)) continue;
                if (Store.ArtificialDelayMs > 0) await Task.Delay(Store.ArtificialDelayMs, ct).ConfigureAwait(false);

                byte[] respPdu = Store.HandlePdu(unit, req[7..]);
                if (unit == 0) continue;

                int respLen = respPdu.Length + 1;
                byte[] resp = new byte[7 + respPdu.Length];
                resp[0] = req[0];
                resp[1] = req[1];
                resp[4] = (byte)(respLen >> 8);
                resp[5] = (byte)(respLen & 0xFF);
                resp[6] = unit;
                Buffer.BlockCopy(respPdu, 0, resp, 7, respPdu.Length);

                Traffic?.Invoke(this, new ModbusTrafficRecord(DateTimeOffset.UtcNow, true, resp, "Slave-UDP", TimeSpan.Zero));
                await _udpClient.SendAsync(resp, resp.Length, result.RemoteEndPoint).ConfigureAwait(false);
            }
            catch { break; }
        }
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), ct).ConfigureAwait(false);
            if (n <= 0) return false;
            offset += n;
        }
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        if (_acceptTask is not null)
        {
            try { await _acceptTask.ConfigureAwait(false); } catch { }
        }
        _cts?.Dispose();
    }
}
