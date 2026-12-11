# Tích hợp `DBI.Drivers.Modbus` vào DBI Modbus Poll

> Mục đích: xác định chính xác thư viện Modbus hiện có của DBI cung cấp gì, còn thiếu gì so với nhu cầu của một công cụ Poll/Test, và cách mở rộng/tích hợp mà không viết lại protocol engine.
>
> Nguồn khảo sát: `C:\Users\ducbu\Documents\GitHub\DBI\src\DBI.Drivers.Modbus` (net8.0, package `DBI.Drivers.Modbus` 1.1.1, MIT).

---

## 1. Kết luận nhanh

- `DBI.Drivers.Modbus` **đã có nền tảng tốt**: Modbus TCP, RTU, ASCII; FC01–06, 0F, 10; CRC16 RTU; MBAP framing; exception classes; data type helpers; test MBAP framing.
- Thư viện **chưa đủ** cho một Modbus Poll app hoàn chỉnh: thiếu timeout cấu hình, raw PDU, FC08/11/17/22/23/43, async/cancellation, reconnect/state events, traffic hooks, kiểm tra response chặt chẽ, LRC verification cho ASCII, và một số transport variant.
- **Không nên viết lại protocol engine.** Nên:
  1. Dùng trực tiếp `IUnifiedModbusMaster` cho TCP/RTU/ASCII.
  2. Bọc bằng `ModbusSession` + `LinkWorker` ở tầng app để serialize, timeout, retry, reconnect, diagnostics.
  3. Mở rộng thư viện theo các API đề xuất ở mục 7 (giữ tương thích ngược).
- App DBI Modbus Poll nên là **.NET 8 + WinForms** (MDI giống Modbus Poll), tham chiếu project `DBI.Drivers.Modbus` khi phát triển và NuGet khi phát hành.

---

## 2. Nguồn và phiên bản

| Thuộc tính | Giá trị |
|---|---|
| Đường dẫn source | `C:\Users\ducbu\Documents\GitHub\DBI\src\DBI.Drivers.Modbus` |
| Project | `DBI.Drivers.Modbus.csproj` |
| Target framework | `net8.0` |
| Package ID | `DBI.Drivers.Modbus` |
| Version | `1.1.1` |
| License | MIT |
| Dependency | `System.IO.Ports` 9.0.8 |
| Test liên quan | `src/DBI.Server.Tests/ModbusMbapFramingTests.cs` |
| Adapter dùng trong gateway | `src/DBI.DriverAdapters.Modbus/ModbusDriver.cs` (chỉ TCP) |

**Cách tham chiếu:**

- Giai đoạn phát triển (cần sửa driver): `<ProjectReference Include="..\DBI\src\DBI.Drivers.Modbus\DBI.Drivers.Modbus.csproj" />`
- Giai đoạn phát hành ổn định: `<PackageReference Include="DBI.Drivers.Modbus" Version="1.1.1" />`

> Nếu app nằm trong solution `DBI.DataGateway.sln`, dùng project reference để tránh lệch phiên bản. Nếu app là repo riêng, có thể dùng NuGet và nâng version khi driver được cập nhật.

---

## 3. API hiện có

### 3.1. Interface chính

`Comm/IUnifiedModbusMaster.cs`:

```csharp
public interface IUnifiedModbusMaster
{
    ushort[] ReadHoldingRegisters(byte slaveId, uint startAddress, ushort numberOfPoints);
    ushort[] ReadInputRegisters(byte slaveId, uint startAddress, ushort numberOfPoints);

    void WriteSingleRegister(byte slaveId, uint address, ushort value);
    void WriteMultipleRegisters(byte slaveId, uint startAddress, ushort[] values);

    bool[] ReadDiscreteInputs(byte slaveId, uint startAddress, ushort numberOfPoints);
    bool[] ReadCoils(byte slaveId, uint startAddress, ushort numberOfPoints);
    void WriteSingleCoil(byte slaveId, uint address, bool value);
    void WriteMultipleCoils(byte slaveId, uint startAddress, bool[] values);

    void Connect();
    void Disconnect();
    bool IsConnected { get; }
}
```

Ngoài ra còn `IModbusMaster` (byte[]-based, legacy) và `IModbusTCPMaster` (ushort unitId) — **không dùng làm API chính** cho app mới; dùng `IUnifiedModbusMaster` để thống nhất TCP/RTU/ASCII.

### 3.2. Master classes

| Class | Constructor chính | Ghi chú |
|---|---|---|
| `TCP.ModbusTCPMaster` | `ModbusTCPMaster(string ipAddress, int port = 502)` | Dùng `ModbusEthernetAdapter`; có transaction ID; validate MBAP Length; đóng session khi lỗi |
| `RTU.ModbusRTUMaster` | `ModbusRTUMaster(string portName, int baudRate, int dataBits = 8, StopBits stopBits = One, Parity parity = None, int readTimeoutMs = 500)` | Có CRC16; inter-frame delay cố định 5 ms; đọc timeout mặc định 500 ms |
| `RTU.ModbusRTUMaster` | `ModbusRTUMaster(SerialPort sp, int readTimeoutMs = 500)` | Cho phép truyền `SerialPort` đã cấu hình |
| `ASCII.ModbusASCIIMaster` | `ModbusASCIIMaster(string portName, int baudRate, int dataBits, StopBits stopBits, Parity parity, int readTimeoutMs = 500)` | Dùng `WriteLine`/`ReadLine`; có LRC builder nhưng chưa verify LRC response |
| `ASCII.ModbusASCIIMaster` | `ModbusASCIIMaster(SerialPort sp, int readTimeoutMs = 500)` | |

Tất cả implement `IUnifiedModbusMaster`, `IDisposable`; các method là **sync**.

### 3.3. Transport adapters

| Adapter | Vai trò | Thông số hard-code |
|---|---|---|
| `Comm.ModbusEthernetAdapter` | TCP client, MBAP framed receive, sticky multi-PDU | Connect timeout 5000 ms; `ReceiveTimeout`/`SendTimeout` 2000 ms; `MaxMbapLength` 260 |
| `Comm.ModbusSerialPortAdapter` | Wrapper `SerialPort`, discard input trước khi gửi | RTU read timeout mặc định 500 ms; inter-frame 5 ms ở master |

### 3.4. Exception

- `Exceptions.ModbusCommunicationException` (base), `ModbusNoResponseException`, `ModbusInvalidResponseException`.
- `INException.*`: `IllegalFunctionException`, `IllegalDataAddressException`, `IllegalDataValueException`, `SlaveDeviceFailureException`, `AcknowledgeException`, `SlaveDeviceBusyException`, `NegativeKnowledgementException`, `MemoryParityErrorException`, `GatewayPathUnavailableException`, `GatewayTargetDeviceFailedToRespondException`, `IllegalModbusModeException`, `IllegalIPAddressException`, `IPAdressNotAvailableException`.
- **Thực tế:** RTU/TCP master thường ném `ModbusCommunicationException` chung cho exception response (mã nằm trong message), chưa map sang exception chuyên biệt. ASCII gọi `ModbusExcetion` nhưng điều kiện `length == 10` chưa chắc đúng cho mọi frame exception.

### 3.5. Data type helpers

`DataTypes/DataType.cs`:

```csharp
public enum DataType
{
    Bit, Byte, Int, DInt, Word, DWord,
    Real1, Real2, DReal1, DReal2, Long1, Long2
}
```

Các class `Bit`, `Word`, `DWord`, `Int`, `DInt`, `Real` có hàm chuyển đổi byte[] ↔ giá trị. Tuy nhiên:

- Chưa có bộ chuyển đổi tổng quát cho 32/64-bit với 4 word order.
- `Word.FromByteArray` / `DWord.FromByteArray` có thứ tự byte riêng; app cần lớp `ValueCodec` riêng để đảm bảo đúng AB CD / CD AB / BA DC / DC BA.
- `Long1/Long2`, `Real1/Real2`, `DReal1/DReal2` chưa thấy implementation đầy đủ trong source; cần kiểm tra/bổ sung nếu dùng.

---

## 4. Ma trận năng lực hiện tại

| Năng lực | TCP | RTU | ASCII | Ghi chú |
|---|---|---|---|---|
| FC01 Read Coils | ✅ | ✅ | ✅ | |
| FC02 Read Discrete Inputs | ✅ | ✅ | ✅ | |
| FC03 Read Holding Registers | ✅ | ✅ | ✅ | |
| FC04 Read Input Registers | ✅ | ✅ | ✅ | |
| FC05 Write Single Coil | ✅ | ✅ | ✅ | |
| FC06 Write Single Register | ✅ | ✅ | ✅ | |
| FC0F Write Multiple Coils | ✅ | ✅ | ✅ | |
| FC10 Write Multiple Registers | ✅ | ✅ | ✅ | |
| FC08 Diagnostics | ❌ | ❌ | ❌ | Cần bổ sung cho Test/Diagnostics |
| FC11 Get Comm Event Counter | ❌ | ❌ | ❌ | |
| FC17 Report Server ID | ❌ | ❌ | ❌ | ASCII có builder `ReportSlaveIDMessage` nhưng master chưa expose |
| FC22 Mask Write Register | ❌ | ❌ | ❌ | |
| FC23 Read/Write Multiple Registers | ❌ | ❌ | ❌ | |
| FC43/14 Read Device Identification | ❌ | ❌ | ❌ | Cần cho profile matching |
| CRC16 verify (RTU) | — | ✅ | — | |
| LRC verify (ASCII) | — | — | ❌ | Builder có LRC, response chưa verify |
| MBAP framing | ✅ | — | — | Có test split/sticky/error |
| Transaction ID check | ✅ | — | — | |
| Unit ID check (read) | ❌ | ❌ | ❌ | Read response chưa kiểm tra unit/function |
| Function code check (read) | ❌ | ❌ | ❌ | Write có kiểm tra |
| Byte count check chặt | ⚠️ | ⚠️ | ⚠️ | Cần kiểm tra `byteCount == quantity*2` |
| Timeout cấu hình | ⚠️ | ⚠️ | ⚠️ | TCP hard-code; RTU/ASCII chỉ read timeout |
| Inter-frame delay cấu hình | — | ❌ | — | RTU cố định 5 ms |
| Retry | ❌ | ❌ | ❌ | App tự làm |
| Reconnect/state event | ❌ | ❌ | ❌ | Delegate `EventConnectionStateChanged` có khai báo nhưng chưa dùng |
| Async/cancellation | ❌ | ❌ | ❌ | Toàn bộ sync; dễ block UI nếu gọi trực tiếp |
| Raw PDU transaction | ❌ | ❌ | ❌ | Cần cho Test Center |
| Traffic tap | ❌ | ❌ | ❌ | Cần cho Traffic Monitor |
| UDP / TLS / RTU-over-TCP | ❌ | — | — | Chưa hỗ trợ |
| Slave/server | ❌ | ❌ | ❌ | Cần cho companion Slave app |

---

## 5. Khoảng trống và ảnh hưởng

| ID | Khoảng trống | Bằng chứng | Ảnh hưởng | Ưu tiên |
|---|---|---|---|---|
| G1 | Timeout/connect timeout hard-code | `ModbusEthernetAdapter` 5000/2000 ms; RTU/ASCII mặc định 500 ms | Không đáp ứng thiết bị chậm, mạng WAN, RS-485 nhiều slave | **P0** |
| G2 | Thiếu FC08/11/17/22/23/43 | `BaseMessage.GetCommands()` chỉ 01–06, 0F, 10 | Không đạt parity Modbus Poll; không đọc device ID | **P0** |
| G3 | Không có raw PDU/ADU transaction | Không có method public nhận byte[] và trả frame | Không làm được Test Center, không phân tích frame lỗi | **P0** |
| G4 | Read response không kiểm tra unit ID/function code/byte count đầy đủ | `ModbusTCPMaster.ParseRegistersResponse` chỉ check TID + length; `ParseCoilsResponse` tương tự | Có thể chấp nhận response sai, đọc sai dữ liệu | **P0** |
| G5 | Exception response không map chuyên biệt | RTU/TCP ném `ModbusCommunicationException` chung | UI khó hiển thị mã lỗi/khắc phục; thống kê exception kém | **P0** |
| G6 | ASCII không verify LRC | `ModbusASCIIMaster.SendAndReceive` chỉ parse payload | Chấp nhận frame hỏng, sai dữ liệu | **P0** |
| G7 | API sync, không cancellation | Toàn bộ `IUnifiedModbusMaster` sync | Gọi trên UI thread gây treo; không hủy scan/timeout sớm | **P0** (wrap) / P1 (driver async) |
| G8 | Không đảm bảo thread-safety | Master dùng chung adapter, không lock | Hai block poll cùng lúc trên một link có thể trộn frame | **P0** (app queue) |
| G9 | Không có reconnect/state event | Không có event/state machine; chỉ `IsConnected` | App phải tự phát hiện và reconnect | **P0** (app supervisor) |
| G10 | Không có traffic hook | Không expose byte Tx/Rx | Traffic Monitor/Test Center không có dữ liệu thô | **P0** (driver hook) |
| G11 | Thiếu UDP/TLS/RTU-over-TCP | Chỉ TCP/RTU/ASCII | Không đạt parity Modbus Poll | **P0** |
| G12 | Validate address/quantity chưa đủ | RTU/ASCII cast `uint`→`ushort`; không check max quantity | Gửi request sai, exception khó hiểu | **P0** |
| G13 | Không có diagnostics counters | Không có thống kê nội bộ | App phải đếm ở wrapper | P1 |
| G14 | Không có server/slave | Chỉ master | Không làm được companion Slave app | P1/P2 |
| G15 | ASCII frame CRLF/exception length chưa chắc đúng | `SendAndReceive` check `length == 10` | Có thể không nhận diện exception đúng | **P0** |

---

## 6. Kiến trúc tích hợp đề xuất

### 6.1. Cấu trúc solution

```
DBI.ModbusPoll.sln
├── DBI.ModbusPoll.App          (WinForms, .NET 8, MDI)
├── DBI.ModbusPoll.Core         (scheduler, session, codec, profiles, logging)
├── DBI.ModbusPoll.Tests        (xUnit, integration với scripted peer)
└── DBI.ModbusSlave.App         (companion, WinForms, P1)
```

`DBI.ModbusPoll.Core` tham chiếu `DBI.Drivers.Modbus` và **không** tham chiếu UI; nhờ vậy có thể tái sử dụng cho CLI/test.

### 6.2. Lớp bọc `ModbusSession`

Mỗi connection vật lý có đúng một `ModbusSession` và một `LinkWorker`:

```
UI/ViewModel
   │ command
   ▼
PollScheduler ──► LinkWorker (Channel<Request>) ──► ModbusSession ──► DBI.Drivers.Modbus
   ▲                    │                                  │
   │                    │                                  ├─ TCP/RTU/ASCII master
   └── events ◄─────────┴────────── TrafficTap ◄───────────┘
```

- `LinkWorker`: hàng đợi tuần tự, ưu tiên write/read-once, inter-frame delay, retry policy, backoff.
- `ModbusSession`: mở/đóng master, kiểm tra `IsConnected`, giữ cấu hình timeout, gọi driver.
- `TrafficTap`: ghi lại request/response thô (nếu driver cung cấp hook; nếu chưa, bọc adapter hoặc thêm event).
- `ConnectionSupervisor`: phát hiện lỗi session, đóng, backoff, reconnect, phát event cho UI.
- `ValueCodec`: chuyển `ushort[]`/`bool[]` thành giá trị theo format/word order/scaling.
- `BlockPoller`: timer riêng cho block, tạo `ReadRequest`, nhận kết quả, cập nhật snapshot.

### 6.3. Quy tắc quan trọng

1. **Không gọi master trực tiếp từ UI thread.** Mọi giao dịch chạy trong `LinkWorker`/`Task.Run`, UI chỉ nhận event.
2. **Một link = một hàng đợi.** Không gọi đồng thời trên cùng master.
3. **Không tự retry ghi.** Chỉ retry đọc (nếu cấu hình).
4. **Timeout ở tầng app** (dùng `CancellationToken`/`Task.WhenAny`) nếu driver chưa hỗ trợ, nhưng lưu ý thread bị block vẫn tiếp tục; ưu tiên bổ sung async vào driver.
5. **Traffic Monitor phải lấy được byte thô** — nếu driver không hook được, thêm `ITrafficSink`/event vào adapter.
6. **Không dùng `ModbusDriver` của gateway** (`DBI.DriverAdapters.Modbus`) vì nó chỉ TCP, block 100 register và phụ thuộc `DBI.Core`; dùng trực tiếp `DBI.Drivers.Modbus`.

---

## 7. Đề xuất API mở rộng cho `DBI.Drivers.Modbus`

> Nguyên tắc: **additive**, giữ nguyên API cũ để gateway hiện tại không hỏng. Có thể implement dần theo P0/P1.

### 7.1. Connection options

```csharp
public sealed class ModbusConnectionOptions
{
    public ModbusTransport Transport { get; init; } // Tcp, Rtu, Ascii, Udp, RtuOverTcp, ...
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 502;
    public string PortName { get; init; } = "COM1";
    public int BaudRate { get; init; } = 19200;
    public int DataBits { get; init; } = 8;
    public Parity Parity { get; init; } = Parity.Even;
    public StopBits StopBits { get; init; } = StopBits.One;
    public int ConnectTimeoutMs { get; init; } = 3000;
    public int ResponseTimeoutMs { get; init; } = 1000;
    public int WriteTimeoutMs { get; init; } = 1000;
    public int InterFrameDelayMs { get; init; } = 20;
    public int Retries { get; init; } = 0;
    public bool RtsToggle { get; init; }
    public int RtsPreDelayMs { get; init; }
    public int RtsPostDelayMs { get; init; }
}
```

### 7.2. Session interface (async + raw)

```csharp
public interface IModbusSession : IAsyncDisposable
{
    bool IsConnected { get; }
    ModbusConnectionOptions Options { get; }

    event EventHandler<ModbusConnectionState>? StateChanged;
    event EventHandler<ModbusTraffic>? Traffic;

    Task ConnectAsync(CancellationToken ct = default);
    Task DisconnectAsync(CancellationToken ct = default);

    Task<ushort[]> ReadHoldingRegistersAsync(byte unitId, ushort address, ushort quantity, CancellationToken ct = default);
    Task<ushort[]> ReadInputRegistersAsync(byte unitId, ushort address, ushort quantity, CancellationToken ct = default);
    Task<bool[]> ReadCoilsAsync(byte unitId, ushort address, ushort quantity, CancellationToken ct = default);
    Task<bool[]> ReadDiscreteInputsAsync(byte unitId, ushort address, ushort quantity, CancellationToken ct = default);

    Task WriteSingleRegisterAsync(byte unitId, ushort address, ushort value, CancellationToken ct = default);
    Task WriteMultipleRegistersAsync(byte unitId, ushort address, ushort[] values, CancellationToken ct = default);
    Task WriteSingleCoilAsync(byte unitId, ushort address, bool value, CancellationToken ct = default);
    Task WriteMultipleCoilsAsync(byte unitId, ushort address, bool[] values, CancellationToken ct = default);

    Task<ModbusRawResponse> TransactRawAsync(ReadOnlyMemory<byte> adu, CancellationToken ct = default);
}
```

`ModbusRawResponse` nên chứa: `byte[] Request`, `byte[] Response`, `TimeSpan Elapsed`, `string? Error`, `byte? ExceptionCode`.

### 7.3. Exception có mã

```csharp
public class ModbusProtocolException : ModbusCommunicationException
{
    public byte FunctionCode { get; }
    public byte ExceptionCode { get; }
    public string ExceptionName { get; }
}
```

Map đầy đủ 01–0B; UI dùng `ExceptionCode` để hiển thị thống kê/khắc phục.

### 7.4. Response validation

- Kiểm tra `UnitId`, `FunctionCode`, `ByteCount == quantity * 2` (register) hoặc `ByteCount` đúng cho coil.
- Kiểm tra độ dài tuyệt đối, không chỉ `>=`.
- Kiểm tra exception frame trước khi parse dữ liệu.
- Với ASCII: verify LRC; với RTU: verify CRC (đã có).

### 7.5. Traffic hook

```csharp
public sealed record ModbusTraffic(
    DateTimeOffset Timestamp,
    TrafficDirection Direction,
    byte[] Frame,
    string? Decoded,
    TimeSpan? Elapsed,
    string? Error);
```

Phát event ở adapter hoặc session; app đăng ký để hiển thị Traffic Monitor và lưu file.

### 7.6. Server/slave API (cho companion Slave app)

```csharp
public interface IModbusServer : IAsyncDisposable
{
    Task StartAsync(ModbusServerOptions options, CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
    IModbusDataStore Data { get; }
    event EventHandler<ModbusServerRequest>? RequestReceived;
}
```

`IModbusDataStore` cho phép đọc/ghi coil/register, đặt giá trị, mô phỏng exception, delay, mất kết nối.

---

## 8. Lộ trình mở rộng driver

### P0 - Đủ cho parity 1.0 (Master)

1. `ModbusConnectionOptions` + timeout cấu hình cho TCP/RTU/ASCII.
2. Validate response chặt (unit/function/byte count) + exception mapping.
3. Raw PDU transaction + traffic event.
4. FC08/11/17/22/23/43/14 (đủ bộ function code của Modbus Poll).
5. UDP, RTU/ASCII over TCP/UDP, TLS (Modbus/TCP Security).
6. Address/quantity validation theo chuẩn.
7. ASCII LRC verification; sửa nhận diện exception.
8. Serial advanced: RTS/DSR/CTS/DTR/remove echo, inter-frame delay cấu hình.
9. Wrapper async/cancellation ở app (nếu chưa sửa driver).

### P1 — Companion Slave + DBI extras

1. Async API native trong driver.
2. Diagnostics counters, retry/backoff, reconnect state machine.
3. Slave/server API cho companion app.
4. Device profile helper, scripting hooks.

### P2 — Mở rộng

1. Multi-connection pooling/pipelining (nếu server hỗ trợ).
2. Performance tuning cho >2000 transaction/s.
3. Linux/macOS nếu cần.

---

## 9. Kiểm thử tích hợp

- **Unit:** `ValueCodec` (28 format, word order), CRC/LRC, quantity validation, exception mapping.
- **Protocol:** scripted TCP peer (theo `ModbusMbapFramingTests`), serial loopback hoặc virtual serial pair; test split frame, sticky frame, timeout, invalid TID, invalid unit, wrong byte count.
- **Integration:** pymodbus/ModbusPal simulator; DBI device lab.
- **UI:** WinAppDriver/White automation cho luồng connect/read/write/log; unit test core.
- **Performance:** loopback TCP 125-register read; đo latency/throughput; serial 9600/19200/115200.

---

## 10. Rủi ro tích hợp

| Rủi ro | Giảm thiểu |
|---|---|
| Sửa driver làm hỏng gateway hiện tại | Additive API; giữ nguyên method cũ; chạy full test `DBI.Server.Tests` |
| Gọi sync master trên UI thread gây treo | Luôn chạy trong `LinkWorker`; thêm async dần |
| Timeout hard-code không phù hợp thiết bị | Ưu tiên P0 options; test nhiều thiết bị |
| Hai block poll cùng link gây trộn frame | Một `LinkWorker`/link; lock/queue |
| Traffic monitor không có dữ liệu thô | Thêm hook ngay từ P0; không chờ đến UI |
| ASCII LRC/frame lỗi | Test frame matrix; sửa verify trước khi dùng production |
| Driver NuGet lệch version | Pin version; project reference trong giai đoạn phát triển |

---

## 11. Kết luận

`DBI.Drivers.Modbus` là **nền tảng phù hợp để tái sử dụng**, nhưng cần một lớp mở rộng/P0 nhất định trước khi có thể làm DBI Modbus Poll đạt parity. Cách tiếp cận tối ưu:

1. **Không fork/rewrite** toàn bộ driver.
2. **Bọc** bằng `ModbusSession`/`LinkWorker` để xử lý scheduling, serialize, timeout, reconnect, diagnostics.
3. **Mở rộng driver** các điểm P0: options timeout, response validation, raw PDU/traffic, FC43/14, exception mapping, LRC.
4. **Dùng WinForms .NET 8** cho UI; **WinForms companion app** cho slave simulator.
5. **Test từng bước** với scripted peer và thiết bị thật trước khi tuyên bố parity.
