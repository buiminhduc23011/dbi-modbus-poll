# Prompt giao việc — triển khai DBI Modbus Poll

> Dùng file này để giao cho một AI coding agent hoặc dev khác. Agent phải đọc các tài liệu trong repo trước khi code.

---

## BẢN NGẮN (copy-paste cho agent)

```text
Bạn là senior .NET desktop engineer. Hãy triển khai dự án DBI Modbus Poll trong repo:
C:\Users\ducbu\Documents\GitHub\dbi-modbus-poll

MỤC TIÊU: làm Y CHANG Modbus Poll (Witte Software 14.1) trên Windows desktop, chỉ phục vụ Modbus.

ĐỌC TRƯỚC KHI LÀM:
- docs/modbus-poll-parity-matrix.md  (checklist parity 1:1)
- docs/dbi-modbus-poll-spec.md        (đặc tả chi tiết)
- docs/dbi-driver-integration.md      (phân tích DBI.Drivers.Modbus + khoảng trống)
- docs/modbus-poll-research.md        (khảo sát Modbus Poll)

QUYẾT ĐỊNH ĐÃ CHỐT (không hỏi lại):
1. Chỉ Modbus; không tích hợp Delta/Omron/Mitsubishi/Siemens/fieldbus khác.
2. Windows desktop, .NET 8, WinForms MDI. Không WPF/Tauri/Electron trong bản chính.
3. Dùng lại thư viện DBI.Drivers.Modbus:
   C:\Users\ducbu\Documents\GitHub\DBI\src\DBI.Drivers.Modbus
   (net8.0, package DBI.Drivers.Modbus 1.1.1). Mở rộng additive, không phá gateway hiện tại.
4. Làm đầy đủ parity 1:1, không cắt tính năng P0. Hành vi mặc định giống Modbus Poll;
   các tính năng DBI (device profile, write safety, diagnostics, API/CLI, tiếng Việt)
   là tùy chọn, không thay đổi hành vi mặc định.
5. Có ghi trên thiết bị production: giữ luồng write giống Modbus Poll, bổ sung tùy chọn
   write-enable/read-back/audit.
6. Có companion app DBI Modbus Slave ở P1, dùng chung core.
7. Register map DBI cụ thể chưa có; dùng profile mẫu, không tự bịa register map.

CÔNG VIỆC NGAY BÂY GIỜ — CHỈ LÀM PHASE 0, KHÔNG LÀM HẾT APP:
A. Tạo solution:
   - DBI.ModbusPoll.sln
   - src/DBI.ModbusPoll.App  (WinForms, net8.0-windows)
   - src/DBI.ModbusPoll.Core (net8.0, không reference UI)
   - src/DBI.ModbusPoll.Tests (xUnit)
B. Driver P0 trong DBI.Drivers.Modbus (additive):
   - ModbusConnectionOptions: timeout, serial RTS/DSR/CTS/DTR, inter-frame delay.
   - Validate response chặt: unit ID, function code, byte count, độ dài.
   - ModbusProtocolException có ExceptionCode 01–0B; map đầy đủ.
   - Raw PDU/ADU transaction + traffic event (Tx/Rx, timestamp, elapsed, error).
   - FC43/14 Read Device Identification.
   - ASCII verify LRC; sửa nhận diện exception.
   - Validate address/quantity theo chuẩn.
C. App Core tối thiểu:
   - ModbusSession bọc IUnifiedModbusMaster (TCP/RTU/ASCII).
   - LinkWorker: hàng đợi tuần tự mỗi link, ưu tiên write/read-once, không gọi driver trên UI thread.
   - ValueCodec: 16/32/64-bit + 4 word order + scaling.
   - CLI harness đọc/ghi đơn giản.
D. Test:
   - xUnit; scripted TCP peer; test split/sticky/timeout/TID/unit/byte-count/LRC/exception.
   - Test ValueCodec golden vector.
E. App shell:
   - WinForms MDI parent, menu/toolbar/status bar cơ bản.
   - Mở/đóng data window rỗng; chưa cần full grid.

QUY TẮC:
- Không sao chép mã/asset/UI của Modbus Poll; chỉ mô phỏng hành vi.
- Không gọi sync driver trên UI thread.
- Không thay đổi API cũ của driver làm hỏng DBI.Server; nếu phải đổi, báo trước.
- Không tự thêm dependency lớn; hỏi trước khi thêm.
- Chạy build/test trước khi báo xong. Không claim pass khi chưa chạy.
- Commit theo phase, conventional commits; không commit file rác.
- Báo cáo: files changed, lệnh đã chạy + kết quả, test pass/fail, rủi ro, đề xuất phase tiếp.

DEFINITION OF DONE PHASE 0:
- Solution build sạch trên Windows.
- Unit test driver P0 + ValueCodec pass.
- CLI/app shell đọc 10 holding register từ simulator qua TCP và RTU.
- Không có lỗi blocker; ghi rõ phần chưa làm (full UI/parity) để chuyển Phase 1.

Bắt đầu bằng việc đọc docs, kiểm tra repo, rồi lập plan ngắn cho Phase 0 trước khi code.
```

---

## BẢN ĐẦY ĐỦ

### 1. Vai trò

Bạn là **senior .NET desktop engineer** có kinh nghiệm:
- WinForms MDI, DataGridView, menu/toolbar/status bar.
- Giao thức Modbus RTU/ASCII/TCP, serial port, TCP/UDP, TLS.
- Kiến trúc tách core/UI, async/cancellation, thread-safety, testing.
- COM interop/OLE Automation (P2), Excel OpenXML (P2).

### 2. Bối cảnh

Repo hiện tại chỉ có tài liệu, chưa có code:

```
C:\Users\ducbu\Documents\GitHub\dbi-modbus-poll
├── README.md
└── docs/
    ├── modbus-poll-parity-matrix.md
    ├── dbi-modbus-poll-spec.md
    ├── dbi-driver-integration.md
    ├── modbus-poll-research.md
    └── templates/...
```

Thư viện protocol hiện có:

```
C:\Users\ducbu\Documents\GitHub\DBI\src\DBI.Drivers.Modbus
```

Package: `DBI.Drivers.Modbus` 1.1.1, net8.0, MIT, dependency `System.IO.Ports` 9.0.8.

### 3. Mục tiêu sản phẩm

**DBI Modbus Poll** là bản **parity 1:1** với Modbus Poll 14.1:
- Cùng chức năng, workflow, menu, dialog, phím tắt, hành vi.
- Chỉ Modbus.
- Windows desktop, .NET 8, WinForms MDI.
- Dùng `DBI.Drivers.Modbus`.
- Có companion `DBI Modbus Slave` ở P1.

### 4. Nguồn sự thật

Đọc theo thứ tự:

1. `docs/modbus-poll-parity-matrix.md` — checklist tính năng P0/P1, hành vi cần giống.
2. `docs/dbi-modbus-poll-spec.md` — đặc tả FR/NFR/UX/nghiệm thu/roadmap.
3. `docs/dbi-driver-integration.md` — API driver hiện có, khoảng trống, API đề xuất.
4. `docs/modbus-poll-research.md` — bối cảnh và điểm mạnh/yếu của Modbus Poll.

Nếu tài liệu mâu thuẫn, ưu tiên:
`parity matrix` > `spec` > `driver integration` > `research`.

### 5. Quyết định đã chốt

Không hỏi lại các mục này:

1. **Chỉ Modbus** — không Delta/Omron/Mitsubishi/Siemens/fieldbus khác.
2. **Windows desktop** — .NET 8 + WinForms MDI. Không WPF/Tauri/Electron trong bản chính.
3. **Dùng `DBI.Drivers.Modbus`** — không viết lại protocol engine; mở rộng additive.
4. **Parity 1:1** — không cắt P0; hành vi mặc định giống Modbus Poll.
5. **Production write** — có; mặc định giống MP, tùy chọn write-enable/read-back/audit.
6. **Slave simulator** — companion app P1.
7. **Register map DBI** — chưa có; dùng profile mẫu; không tự bịa.

### 6. Kiến trúc bắt buộc

```
DBI.ModbusPoll.sln
├── src/DBI.ModbusPoll.App          (WinForms net8.0-windows, MDI)
├── src/DBI.ModbusPoll.Core         (net8.0, không reference UI)
├── src/DBI.ModbusPoll.Tests        (xUnit)
└── src/DBI.ModbusSlave.App         (P1, WinForms)
```

Luồng:

```
UI (MDI) → Application services → LinkWorker (1 queue/link) → ModbusSession → DBI.Drivers.Modbus
```

Quy tắc:
- Mỗi connection vật lý có đúng một `LinkWorker`/hàng đợi.
- Không gọi master trực tiếp trên UI thread.
- Không gửi chồng request trên cùng link.
- Write ưu tiên hơn poll; không auto-retry write.
- `ValueCodec` xử lý 16/32/64-bit và 4 word order.
- `ConnectionSupervisor` xử lý reconnect/backoff/state.
- `TrafficTap` nhận frame Tx/Rx từ driver.

### 7. Phase 0 — phạm vi bắt buộc

Chỉ làm Phase 0 trước; báo cáo và chờ review trước Phase 1.

#### 7.1. Solution skeleton

- `DBI.ModbusPoll.sln`
- `DBI.ModbusPoll.App` — WinForms, `net8.0-windows`, MDI parent, menu/toolbar/status bar tối thiểu.
- `DBI.ModbusPoll.Core` — class library `net8.0`, không reference WinForms.
- `DBI.ModbusPoll.Tests` — xUnit.
- Project reference tới `DBI.Drivers.Modbus` trong giai đoạn phát triển.

#### 7.2. Driver P0 (additive)

Tạo các API mới, không phá API cũ:

- `ModbusConnectionOptions`:
  - TCP: host, port, connect timeout, response timeout, keep-alive.
  - Serial: port, baud, data bits, parity, stop bits, read/write timeout.
  - RTS toggle + pre/post delay; DSR/CTS/DTR; remove echo.
  - inter-frame delay, retries, backoff.
- `ModbusProtocolException`:
  - `FunctionCode`, `ExceptionCode`, `ExceptionName`.
  - Map 01–0B; RTU/TCP/ASCII đều dùng.
- `IModbusSession`/wrapper:
  - `ConnectAsync`, `DisconnectAsync`, reads/writes async, `TransactRawAsync`.
  - `StateChanged`, `Traffic` events.
- `ModbusTraffic`:
  - Timestamp, direction, frame, decoded, elapsed, error.
- FC43/14 Read Device Identification.
- Validate response:
  - Unit ID, function code, byte count = quantity × 2 (register) / đúng coil.
  - Độ dài tuyệt đối, exception frame trước khi parse.
- ASCII:
  - Verify LRC; nhận diện exception đúng; CRLF đúng.
- Validate address/quantity:
  - 0–65535; quantity theo FC; không cast mất dữ liệu.

#### 7.3. Core tối thiểu

- `ModbusSession` bọc `IUnifiedModbusMaster` cho TCP/RTU/ASCII.
- `LinkWorker` dùng `Channel`/queue, priority write/read-once.
- `ValueCodec`:
  - int16/uint16/hex/binary/ASCII.
  - int32/uint32/int64/uint64/float32/float64.
  - AB CD, CD AB, BA DC, DC BA.
  - scaling 2 điểm.
- `ConnectionSupervisor` cơ bản: phát hiện mất kết nối, reconnect/backoff.
- CLI harness: `read`/`write`/`scan` đơn giản, JSON output.

#### 7.4. App shell

- MDI parent, menu File/Connection/Setup/Display/Function/Help.
- Toolbar: Connect/Disconnect/New/Read-Write Definition/Read Once.
- Status bar: Connected/Disabled, Tx/Error, latency.
- Mở/đóng data window rỗng; chưa cần full grid/format.

#### 7.5. Test Phase 0

- Unit:
  - CRC16/LRC; word order; scaling; address conversion; quantity validation.
  - Exception mapping.
- Protocol:
  - Scripted TCP peer (tham khảo `DBI.Server.Tests/ModbusMbapFramingTests.cs`).
  - Split frame, sticky multi-PDU, timeout, invalid TID, wrong unit, wrong byte count.
  - RTU loopback/virtual serial pair nếu có.
- Integration:
  - pymodbus/ModbusPal hoặc scripted peer.
- UI smoke:
  - Mở app, tạo data window rỗng, đóng/mở lại.

#### 7.6. Definition of Done Phase 0

- `dotnet build DBI.ModbusPoll.sln -c Release` pass.
- `dotnet test` pass.
- CLI/app shell đọc 10 holding register từ simulator qua TCP và RTU.
- Không gọi driver trên UI thread.
- Báo cáo rõ:
  - Files changed.
  - Lệnh đã chạy + kết quả.
  - Test pass/fail.
  - Phần chưa làm.
  - Rủi ro.
  - Đề xuất Phase 1.

### 8. Phase 1 — parity lõi (chỉ sau khi Phase 0 pass)

- Serial RTU/ASCII + TCP; timeout/retry/reconnect; nhiều connection.
- Read/Write Definition đầy đủ: slave ID, function, address, quantity, scan rate, disabled, once, disable-on-error, rows, hide name, address in cell, PLC base 1, 6-digit, Enron/Daniel.
- MDI data window; grid alias/address/value.
- 28 format, format per cell, font, scaling, conditional colors, value names, copy/paste, print/preview.
- Write dialog, multiple write, broadcast, close-on-OK.
- Workspace `.dbipoll`/`.dbipollwin`, autosave, export CSV.
- Log text; traffic; Test Center raw frame + CRC/LRC; Address/Slave Scan.
- Status line/exception; F1/Shift+F1; tiếng Việt/Anh.

### 9. Phase 2 — parity đầy đủ

- Excel logging trực tiếp (OpenXML/ClosedXML).
- Chart 12 series, modes, zoom/pan, export CSV/PNG.
- OLE/COM `Application`/`Document`, data properties, formats, colors, save.
- FC08/11/17/22/23; TLS; UDP; RTU/ASCII over TCP/UDP; dynamic write simulation.
- Export `.mbs`; import `.mbw/.mbp` best-effort.
- Performance/soak/parity comparison.

### 10. Phase 3 — DBI extras + Slave

- Device profile/register map; write safety/audit/read-back tùy chọn; diagnostics dashboard; CLI/REST API; alarm/historian chọn lọc.
- `DBI.ModbusSlave` companion: TCP/RTU/ASCII server, data windows, simulation, exception/latency, import/export, traffic/log.

### 11. Quy tắc code

- C# nullable enabled; async/await; `CancellationToken` xuyên suốt.
- Không block UI thread; dùng `LinkWorker`/`Task.Run` cho driver sync.
- Không dùng `Thread.Sleep` trong UI; dùng timer/async.
- Logging có cấu trúc; không log secret.
- Dependency injection cho Core; testable.
- Unit test cho logic protocol/format/scheduler.
- Không copy mã/asset/UI của Modbus Poll.
- Giữ tương thích API cũ của `DBI.Drivers.Modbus`; chạy `DBI.Server.Tests` nếu sửa driver.
- Commit theo phase:
  - `feat(driver): add configurable Modbus connection options`
  - `feat(core): add modbus session and link worker`
  - `feat(app): add WinForms MDI shell`
- Không commit file build/obj/bin, secret, log.

### 12. Cách làm việc

1. Đọc docs, kiểm tra repo và driver.
2. Lập plan ngắn Phase 0 (file `plan.md` hoặc comment trong PR).
3. Implement Phase 0.
4. Chạy build/test.
5. Báo cáo theo mẫu.
6. Chờ review trước Phase 1.

### 13. Khi nào được hỏi lại

Chỉ hỏi khi:
- Cần thay đổi API cũ của driver gây breaking change.
- Cần thêm dependency lớn (TLS library, UI framework, COM host).
- Cần cắt bớt tính năng P0.
- Cần quyền truy cập thiết bị/register map thật.
- Gặp lỗi build/test không tự xử lý được sau 2 lần thử.

Không hỏi lại các quyết định đã chốt ở mục 5.
