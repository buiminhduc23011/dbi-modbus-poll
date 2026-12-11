# Prompt giao việc — hoàn thiện parity Modbus Poll (vá các gap P0)

## 0. Vai trò

Bạn là **senior .NET desktop engineer** có kinh nghiệm:
- WinForms MDI, DataGridView, menu/toolbar/status bar.
- Modbus RTU/ASCII/TCP/UDP/TLS, serial port, transaction framing.
- Async/cancellation, thread-safety, test tự động.
- COM interop/OLE Automation trên Windows.
- OpenXML không phụ thuộc Excel interop.

Bạn làm việc trực tiếp trong repo:

```text
C:\Users\ducbu\Documents\GitHub\dbi-modbus-poll
```

Mục tiêu là **hoàn thiện các mục P0 còn thiếu/mới đạt một phần** để tiến tới parity 1:1 với Modbus Poll 14.x. Không làm lại từ đầu, không cắt bớt P0, không thay đổi hành vi mặc định đang giống Modbus Poll.

---

## 1. Trạng thái hiện tại (đã kiểm chứng)

- `dotnet build DBI.ModbusPoll.sln` → pass, 0 warning/error.
- `dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj` → 34/34 pass.
- Đã có:
  - Modbus TCP/UDP/RTU/ASCII, RTU/ASCII over TCP/UDP, TLS cơ bản.
  - FC01–FC06, FC15, FC16.
  - MDI data window, Read/Write Definition, address base 0/1, 6-digit, Enron một phần.
  - 29 display format, scaling, value names, conditional colors cơ bản.
  - Text log, chart real-time cơ bản, traffic monitor, Test Center (TCP), scan.
  - Workspace `.dbipoll`/`.dbipollwin`, autosave.
  - DBI Modbus Slave companion, CLI, write safety/audit.

Các gap/lỗi P0 đã xác nhận:
1. Chưa hỗ trợ nhiều connection cùng lúc; `Form1` chỉ có một `_session`.
2. Broadcast (Slave ID 0) trên TCP/RTU/ASCII vẫn chờ response → timeout/lỗi.
3. FC08/11/17/22/23/43 và raw PDU/ADU chỉ chạy trên TCP; serial RTU/ASCII không hỗ trợ.
4. Chưa có OLE/COM Automation.
5. `RemoveEcho`, RTS pre/post delay, KeepAlive bị lưu nhưng không được áp dụng.
6. Chart thiếu UI chỉnh series/trục phải/offset/màu; chart/log không được lưu vào workspace.
7. Font theo từng ô chưa được áp dụng khi refresh grid.
8. Chưa ghi nhiều ô đang chọn bằng một transaction.
9. Grid thiếu quality/raw/timestamp, search/filter, paste giá trị.
10. Excel logging chỉ ghi file khi `Dispose`.
11. Context help mới là MessageBox; chưa có Shift+F1.

---

## 2. Nguồn sự thật

Đọc trước khi code, theo thứ tự ưu tiên:

1. `docs/modbus-poll-parity-matrix.md`
2. `docs/dbi-modbus-poll-spec.md`
3. `docs/dbi-driver-integration.md`
4. `docs/IMPLEMENTATION-PROMPT.md`
5. Source hiện tại:
   - `src/DBI.ModbusPoll.App`
   - `src/DBI.ModbusPoll.Core`
   - `src/DBI.ModbusPoll.Tests`
   - `src/DBI.ModbusPoll.Cli`
   - `src/DBI.ModbusSlave.App`
6. Driver hiện có:
   - `C:\Users\ducbu\Documents\GitHub\DBI\src\DBI.Drivers.Modbus`

Nếu tài liệu mâu thuẫn: **parity matrix > spec > driver integration > research**.

---

## 3. Quy tắc bắt buộc

- .NET 8, WinForms, C# nullable, async/await, `CancellationToken` xuyên suốt.
- Không gọi driver sync trên UI thread. Mọi thao tác link phải qua `LinkWorker`/`ModbusSession`/`ConnectionSupervisor`.
- Không gửi chồng request trên cùng một link.
- Write ưu tiên hơn poll; không auto-retry write.
- Giữ API cũ của `DBI.Drivers.Modbus`; chỉ thêm overload/interface mới (additive), không phá `DBI.Server`.
- Không copy mã/asset/UI của Modbus Poll; chỉ mô phỏng hành vi.
- Không thêm dependency lớn (Excel interop, chart library, COM framework) nếu chưa thật cần. Ưu tiên BCL/OpenXML tự viết như hiện tại.
- Không commit `bin/`, `obj/`, log, file rác.
- Commit theo phase, conventional commits:
  - `feat(core): add multi-connection manager`
  - `feat(driver): support raw pdu and no-response writes`
  - `feat(app): add chart settings persistence`
  - `feat(automation): add ole com application and document`
- Sau mỗi phase: chạy build + test, báo cáo rõ files changed, commands, kết quả, rủi ro, phần chưa làm.
- Không nhảy phase khi phase trước chưa pass. Không tự ý cắt P0.

---

## 4. Phase 1 — Connection, transport, broadcast, raw PDU

### 4.1. Đa kết nối (multi-connection)

**Mục tiêu:** nhiều connection serial/TCP/UDP/TLS cùng lúc; mỗi block gắn đúng connection; save/load workspace giữ đủ connection.

**Việc cần làm:**
- Tạo `ConnectionManager` trong `DBI.ModbusPoll.Core`:
  - quản lý `ConnectionProfile.Id -> ModbusSession`.
  - `ConnectAsync(profile)`, `DisconnectAsync(connectionId)`, `GetSession(connectionId)`, `Sessions`, `StateChanged`.
  - dispose an toàn tất cả session.
- Sửa `Form1`:
  - bỏ phụ thuộc một `_session`/`_activeProfile` duy nhất.
  - giữ `List<ConnectionProfile>` + `ConnectionManager`.
  - menu `Connection` có danh sách connection, connect/disconnect từng connection, recent connections.
  - data window mới dùng connection đang chọn.
- `PollScheduler.RegisterOrUpdate` phải resolve session theo `PollBlock.ConnectionId`, không dùng một session toàn cục.
- `DataWindowForm`/`Form1` truyền resolver:
  - `() => connectionManager.GetSession(block.ConnectionId)`.
- `WorkspaceDocument.Connections` lưu **tất cả** connection; load khôi phục đủ.
- Mỗi data window hiển thị connection name/ID trong title/header.

**Files chính:**
- `src/DBI.ModbusPoll.Core/ConnectionManager.cs` (mới)
- `src/DBI.ModbusPoll.App/Form1.cs`
- `src/DBI.ModbusPoll.App/DataWindowForm.cs`
- `src/DBI.ModbusPoll.Core/WorkspaceService.cs`
- `src/DBI.ModbusPoll.Core/PollScheduler.cs`

**Acceptance:**
- Mở 2 data window dùng 2 connection khác nhau (ví dụ 2 TCP slave server) và poll đồng thời; dữ liệu độc lập.
- Disconnect connection A không ảnh hưởng connection B.
- Save workspace, mở lại: đủ connection + đúng block gắn đúng connection.
- Có unit test/integration test với 2 `ModbusSlaveServer` TCP.

---

### 4.2. Broadcast (Slave ID 0) không chờ response

**Mục tiêu:** ghi broadcast hoàn tất ngay, không timeout, không đọc response, trên mọi transport.

**Việc cần làm:**
- Thêm đường ghi **no-response** additive:
  - TCP: gửi MBAP, không gọi `ReadMbapFrame`.
  - RTU: gửi frame, chờ inter-frame delay, không đọc response.
  - ASCII: gửi frame, chờ inter-frame delay, không đọc response.
- Có thể thêm interface/overload mới, ví dụ:
  - `IModbusNoResponseWriter` hoặc
  - `WriteSingleCoil(..., bool expectResponse)`, `WriteSingleRegister(..., bool expectResponse)`, `WriteMultipleCoils(..., bool expectResponse)`, `WriteMultipleRegisters(..., bool expectResponse)`.
- `UnifiedMasterTransportSession` phải truyền `expectResponse: unitId != 0` cho mọi write.
- Các transport custom (`ModbusUdpTransportSession`, `ModbusStreamTransportSession`) đã có `expectResponse`; đảm bảo dùng đúng.
- `WriteDialog` giữ cảnh báo broadcast hiện có; sau khi gửi broadcast hiển thị trạng thái “không xác nhận” thay vì lỗi timeout.

**Files chính:**
- `src/DBI.ModbusPoll.Core/AdvancedTransports.cs`
- `src/DBI.ModbusPoll.Core/ModbusSession.cs`
- `src/DBI.ModbusPoll.App/WriteDialog.cs`
- Driver additive:
  - `DBI.Drivers.Modbus/TCP/ModbusTCPMaster.cs`
  - `DBI.Drivers.Modbus/RTU/ModbusRTUMaster.cs`
  - `DBI.Drivers.Modbus/ASCII/ModbusASCIIMaster.cs`

**Acceptance:**
- TCP: gửi write unit 0 tới peer không trả response; hoàn tất < 200 ms, không exception, không treo UI.
- RTU/ASCII: test với fake transport/loopback; xác nhận không đọc response.
- Write unit != 0 vẫn nhận response và validate như cũ.
- Có unit test cho no-response path.

---

### 4.3. Raw PDU/ADU + FC mở rộng trên mọi transport

**Mục tiêu:** FC08, FC11, FC17, FC22, FC23, FC43/14 và Test Center raw PDU/ADU hoạt động cả RTU/ASCII, không chỉ TCP.

**Việc cần làm:**
- Bổ sung raw transaction additive cho RTU/ASCII:
  - `TransactPdu(byte unitId, byte[] pdu, bool expectResponse = true)`.
  - `TransactAdu(byte[] adu, bool expectResponse = true)`.
  - Validate response (unit, function, exception, CRC/LRC) như các FC chuẩn.
- `UnifiedMasterTransportSession.TransactPdu`/`TransactRaw` hỗ trợ tất cả driver concrete, không throw `NotSupportedException` cho RTU/ASCII.
- `ModbusSession` đảm bảo các method FC08/11/17/22/23/43 dùng raw path hoạt động trên mọi transport.
- `TestCenterForm`: PDU và ADU hoạt động trên serial; hiển thị Tx/Rx đúng.
- Nếu driver không đủ API, thêm API mới vào driver (additive), không sửa hành vi cũ.

**Acceptance:**
- Test Center gửi raw PDU/ADU trên TCP, RTU, ASCII (dùng fake/loopback nếu không có phần cứng).
- FC08/11/17/22/23/43 trên RTU/ASCII không còn `NotSupportedException`.
- Có unit test build/parse PDU cho từng FC.
- Có integration test TCP cho FC43/14 và FC23 (đã có một phần, mở rộng).

---

### 4.4. Tuỳ chọn serial nâng cao

**Mục tiêu:** `RemoveEcho`, RTS pre/post delay, KeepAlive thực sự có tác dụng.

**Việc cần làm:**
- Mở rộng `ModbusConnectionOptions` (additive):
  - `RemoveEcho`
  - `RtsPreDelayMs`
  - `RtsPostDelayMs`
  - `KeepAlive`
- Áp dụng:
  - `RtsEnable` + pre/post delay trong serial adapter/RTU/ASCII master.
  - `RemoveEcho`: loại bỏ echo của request trước khi đọc response.
  - `KeepAlive`: set socket option trong `ModbusEthernetAdapter.Connect`.
- `ConnectionProfile.ToDriverOptions()` map đủ các field.
- `ConnectionDialog` bổ sung control cho pre/post delay, remove echo (đã có), keep-alive.
- Không làm thay đổi hành vi mặc định khi các option tắt.

**Acceptance:**
- Unit test `ToDriverOptions` map đúng.
- Manual test với USB-RS485/loopback nếu có; nếu không, test bằng fake serial adapter.
- KeepAlive được set trên `TcpClient` (có test/reflection hoặc integration).

---

## 5. Phase 2 — Workspace, chart, logging persistence

### 5.1. Lưu chart settings

**Mục tiêu:** chart giữ series, màu, trục phải, offset, title, visible, background khi save/load workspace.

**Việc cần làm:**
- Thêm model vào Core, ví dụ:
  - `ChartConfig`
  - `ChartSeriesConfig`
- Mở rộng `WorkspaceDocument`:
  - `List<ChartConfig> Charts`
  - `ChartWindowX/Y/Width/Height` nếu cần.
- `ChartForm`:
  - dialog “Chart Settings” cho từng series: title, color, right axis, offset, visible.
  - cho phép chọn series từ cell/window; lưu key ổn định (`blockId:offset`).
  - khôi phục settings khi mở workspace.
- `Form1`:
  - lưu/khôi phục chart config cùng workspace.
  - khi link cell, dùng config hiện có, không luôn `rightAxis = false`.

**Files chính:**
- `src/DBI.ModbusPoll.Core/WorkspaceService.cs`
- `src/DBI.ModbusPoll.App/ChartForm.cs`
- `src/DBI.ModbusPoll.App/Form1.cs`
- `src/DBI.ModbusPoll.App/DataWindowForm.cs`

**Acceptance:**
- Unit test round-trip workspace có chart config.
- Mở chart, đổi màu/trục/offset/title, save workspace, mở lại → giữ nguyên.
- 12 series vẫn hoạt động; quá 12 series báo rõ.

---

### 5.2. Lưu log settings

**Mục tiêu:** workspace lưu/khôi phục cấu hình text log và Excel log.

**Việc cần làm:**
- Thêm `LogSettings` vào `WorkspaceDocument`:
  - text log config (path, delimiter, interval, on-change, errors, date, ms, header, append, flush, midnight).
  - Excel log config (path, max rows nếu có).
- `Form1`:
  - lưu config khi start log.
  - khi mở workspace, khôi phục config; không tự start nếu người dùng chưa bật (hoặc có option “start on open”).
- Không lưu secret/token.

**Acceptance:**
- Save/load workspace giữ log config.
- Start log sau khi mở workspace dùng đúng config.

---

## 6. Phase 3 — Grid, write, cell display parity

### 6.1. Font theo từng ô

- Trong `DataWindowForm.RefreshGridFromSnapshot`/`RebuildRows`, áp dụng `cell.FontFamily` + `cell.FontSize` cho đúng row/cell.
- Giữ font mặc định nếu cell không có font riêng.
- Không tạo quá nhiều `Font` object mỗi lần refresh; cache theo family/size và dispose khi đóng form.

**Acceptance:** chọn font cho một ô, refresh dữ liệu, font vẫn giữ; save/load workspace giữ font.

---

### 6.2. Ghi nhiều ô đang chọn

**Mục tiêu:** chọn nhiều register/coil trong grid → mở write dialog → ghi một lần bằng FC15/FC16 đúng địa chỉ.

**Việc cần làm:**
- `DataWindowForm`:
  - lấy vùng chọn (contiguous rows; nếu không contiguous, báo lỗi rõ).
  - mở `WriteDialog` với address bắt đầu, quantity, danh sách giá trị hiện tại.
- `WriteDialog`:
  - hiển thị nhiều dòng giá trị cũ → mới.
  - cho phép sửa từng giá trị hoặc nhập danh sách.
  - chọn FC15/FC16 tự động theo loại block.
  - ghi một transaction; không ghi lần lượt từng ô nếu người dùng chọn nhiều.
- Tách logic lập kế hoạch ghi thành service test được, ví dụ `WritePlanner`.

**Acceptance:**
- Chọn 5 holding register liên tiếp, nhập 5 giá trị, ghi bằng FC16 một lần; slave nhận đúng.
- Chọn 5 coil, ghi bằng FC15 một lần.
- Chọn không liên tục báo lỗi rõ.
- Có unit test cho `WritePlanner` (địa chỉ, quantity, giá trị, function).

---

### 6.3. Grid parity: quality/raw/timestamp, search/filter, paste values

**Việc cần làm:**
- Thêm cột có thể bật/tắt:
  - Quality
  - Timestamp
  - Raw hex
- Hiển thị `Stale`/`Timeout`/`Exception` rõ ràng; không hiển thị giá trị cũ gây hiểu nhầm.
- Thêm thanh search/filter:
  - theo text (name/address/value)
  - theo quality
  - theo khoảng giá trị
- Copy/paste:
  - copy vùng chọn ra clipboard dạng tab-separated.
  - paste giá trị từ clipboard vào vùng chọn: parse số theo format hiện tại, mở multi-write hoặc ghi trực tiếp theo xác nhận.
  - vẫn giữ paste tên như hiện tại.
- Thêm tùy chọn delimiter CSV (comma/semicolon/tab) trong UI export.

**Acceptance:**
- Bật/tắt cột quality/raw/timestamp; dữ liệu đúng.
- Filter 10.000 dòng (hoặc 2.000 rows hiện tại) không treo UI.
- Copy 5 giá trị, paste vào 5 ô → ghi đúng.
- Unit test cho parse/paste value và filter logic nếu tách service.

---

### 6.4. Conditional colors và Value Names

- `ConditionalColorsDialog` bổ sung:
  - normal foreground/background
  - rule 1/2 foreground/background
  - giữ 7 toán tử + bitwise AND 16-bit.
- `ValueNamesDialog` bổ sung Export ra file text.
- `ScalingDialog` bổ sung hiển thị raw + scaled nếu bật (tùy chọn).

**Acceptance:** cấu hình màu normal/rule được lưu; Value Names export/import round-trip.

---

## 7. Phase 4 — OLE/COM Automation

**Mục tiêu:** cung cấp bề mặt automation tương đương Modbus Poll, tối thiểu cho VBA/PowerShell.

**Việc cần làm:**
- Tạo project mới (khuyến nghị):
  - `src/DBI.ModbusPoll.Automation` (`net8.0-windows`)
  - reference `DBI.ModbusPoll.Core`.
- Bật COM hosting:
  - `<EnableComHosting>true</EnableComHosting>`
  - `[assembly: ComVisible(true)]`
  - class `[ComVisible(true)]`, `[Guid(...)]`, `[ProgId("DBIModbusPoll.Application")]`, `[ClassInterface(ClassInterfaceType.AutoDual)]`.
- `Application`:
  - Connection, IPAddress, ServerPort, ConnectTimeout, ResponseTimeout, DelayBetweenPolls, SerialPort, BaudRate, DataBits, Parity, StopBits, Mode, OpenConnection, CloseConnection, ShowCommunicationTraffic.
- `Document`:
  - ReadCoils, ReadDiscreteInputs, ReadHoldingRegisters, ReadInputRegisters.
  - WriteSingleCoil, WriteSingleRegister, WriteMultipleCoils, WriteMultipleRegisters.
  - ShowWindow, Rows, EnableRefresh, SetFormat, SetName, ResizeAllColumns, ResizeWindow, Save, ReadResult.
  - Data arrays: SRegisters, URegisters, Floats, Doubles, Ints_32, UInts_32, Ints_64, UInts_64, Coils.
  - ByteOrder, SetFormat, GetFormat, FormatAll.
  - ColorsSetColors, ColorsSetRules, ColorsClear, ColorsUpdateCell.
  - Workspace save/open.
- Có thể cung cấp alias `Mbpoll.Application`/`Mbpoll.Document` nếu không xung đột; mặc định dùng `DBIModbusPoll.*`.
- Document cách đăng ký (regasm/ComHost) và cách test bằng PowerShell:
  - `New-Object -ComObject DBIModbusPoll.Application`.

**Acceptance:**
- Build automation project trên Windows.
- Sau khi đăng ký, PowerShell tạo được COM object; đọc/ghi được 1 register qua TCP slave.
- Không làm hỏng app WinForms hiện tại.
- Có test reflection kiểm tra `ComVisible`/`ProgId`; test tích hợp COM có thể skip nếu môi trường không đăng ký được, nhưng phải ghi rõ.

---

## 8. Phase 5 — Excel live, help, minor parity

### 8.1. Excel logging live

- `ExcelLogService` flush định kỳ (ví dụ mỗi 5 giây hoặc mỗi 100 dòng) và khi stop.
- Ghi atomic: ghi file tạm rồi replace để tránh hỏng file.
- Giữ giới hạn dòng/sheet; không giữ toàn bộ dữ liệu vô hạn trong memory.
- Test: log vài dòng, gọi flush trước `Dispose`, đọc file thấy dữ liệu; mở bằng Excel/LibreOffice nếu có.

### 8.2. Context help

- F1 mở help thực sự (form/tài liệu), không chỉ MessageBox.
- Shift+F1 bật context help; dùng `HelpProvider` hoặc `HelpRequested` cho các control/dialog chính:
  - Connection, Read/Write Definition, Write, Log, Chart, Scan, Test Center.
- Có nội dung help ngắn cho từng dialog.

### 8.3. Minor parity

- Recent connections menu (dùng `_recentConnections` hiện có).
- Cảnh báo unsaved changes khi đóng app/workspace.
- Khôi phục `WindowState` (maximize/minimize) từ workspace.
- CSV export cho chọn delimiter.
- Value Names export.
- Traffic serial hiển thị frame thật nếu driver hỗ trợ; nếu không, ghi rõ là synthetic.
- Import `.mbw/.mbp` best-effort (P1, có thể để cuối).
- Cân nhắc localization tiếng Việt nếu thời gian cho phép; không làm giảm parity.

---

## 9. Test bắt buộc

Bổ sung test cho các phần mới:

- `ConnectionManager`: 2 connection TCP tới 2 slave server; poll độc lập; dispose.
- Broadcast:
  - TCP peer không response; write unit 0 hoàn tất nhanh.
  - fake transport cho RTU/ASCII no-response.
- Raw PDU/ADU:
  - build/parse PDU cho FC08/11/17/22/23/43.
  - fake transport cho RTU/ASCII.
- `ConnectionProfile.ToDriverOptions` map đủ advanced options.
- `WorkspaceService` round-trip:
  - nhiều connection
  - chart config
  - log settings
  - cell font/scaling/colors/value names.
- `WritePlanner` multi-cell.
- Excel flush trước Dispose.
- Giữ nguyên 34 test cũ, không regression.
- Nếu có thể: TLS test với certificate tự ký; performance smoke 2.000 rows.

Chạy tối thiểu:

```bash
dotnet build DBI.ModbusPoll.sln -c Debug
dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj
dotnet build DBI.ModbusPoll.sln -c Release
```

Nếu sửa driver, chạy thêm test của `DBI.Server`/`DBI.Drivers.Modbus` nếu có.

---

## 10. Definition of Done

Một phase chỉ được coi là xong khi:

1. Build sạch, 0 warning/error.
2. Test cũ + test mới pass.
3. Không gọi driver sync trên UI thread.
4. Không phá API cũ của driver/Core.
5. Hành vi mặc định (khi tắt DBI extras) vẫn giống Modbus Poll.
6. Có báo cáo:
   - Files changed.
   - Commands + kết quả.
   - Test pass/fail.
   - Phần chưa làm / blocker.
   - Rủi ro.
   - Đề xuất phase tiếp.

Toàn bộ P0 trong `docs/modbus-poll-parity-matrix.md` phải được đánh dấu:
- **Done** nếu đã có + test.
- **Partial** kèm lý do và kế hoạch.
- **Blocked** kèm blocker cụ thể.

Không được tuyên bố “đủ parity” nếu còn mục P0 partial/blocked.

---

## 11. Thứ tự thực hiện

1. Phase 1: multi-connection → broadcast → raw PDU/FC mở rộng → serial advanced options.
2. Phase 2: workspace/chart/log persistence.
3. Phase 3: font per cell → multi-cell write → grid parity/colors/value names.
4. Phase 4: OLE/COM.
5. Phase 5: Excel live → context help → minor parity.
6. Chạy full test + cập nhật báo cáo.

Bắt đầu bằng việc đọc docs + source, lập plan ngắn cho Phase 1 (file `plan-phase1.md` hoặc comment trong PR), rồi implement. Không hỏi lại các quyết định đã chốt trong tài liệu; chỉ hỏi khi gặp blocker thật sự về driver/phần cứng/COM registration.
