# Ma trận parity 1:1 — DBI Modbus Poll vs Modbus Poll

> Mục tiêu: **làm y chang Modbus Poll** (baseline 14.1) về chức năng, workflow, menu, dialog, phím tắt và hành vi; chỉ thay thế nền tảng/engine bằng **.NET 8 + `DBI.Drivers.Modbus`** và bổ sung các tính năng DBI ở chế độ tùy chọn.
>
> Quy ước:
> - **P0**: bắt buộc có trong bản parity 1.0.
> - **P1**: companion slave app hoặc bổ sung DBI sau parity.
> - **P2**: mở rộng, không bắt buộc.
> - “Giống MP” = hành vi/menu/dialog giống Modbus Poll.

---

## 1. Tổng hợp theo nhóm

| # | Nhóm | Tính năng Modbus Poll | Hành vi yêu cầu (giống MP) | DBI | Ưu tiên | Trạng thái kiểm chứng |
|---|---|---|---|---|---|---|
| 1 | Kết nối | Serial RTU | COM, baud, data bits, parity, stop bits; timeout; delay between polls; custom baud | `DBI.Drivers.Modbus.RTU.ModbusRTUMaster` | P0 | Partial · Frame và adapter giả pass. Cần kiểm tra serial vật lý. |
| 2 | Kết nối | Serial ASCII | Cùng tham số serial; khung `:`…CRLF; LRC | `DBI.Drivers.Modbus.ASCII.ModbusASCIIMaster` | P0 | Partial · Frame và adapter giả pass. Cần kiểm tra serial vật lý. |
| 3 | Kết nối | Modbus TCP/IP | IP/host, port 502, connect timeout, response timeout, IPv4/IPv6 | `ModbusTCPMaster` | P0 | Partial · TCP IPv4 đã pass. Cần kiểm tra IPv6. |
| 4 | Kết nối | Modbus/TCP Security | TLS, port 802, certificate/CA | Cần mở rộng driver | P0 | Partial · Có TLS và client certificate. Cần test CA, từ chối cert sai và peer TLS. |
| 5 | Kết nối | Modbus UDP/IP | UDP datagram, port 502 | Cần mở rộng driver | P0 | Done · UDP loopback trong EndToEndSlaveTests. |
| 6 | Kết nối | RTU/ASCII over TCP/IP | Đóng gói RTU/ASCII trong TCP | Cần mở rộng driver | P0 | Partial · Có các transport đóng gói. Cần test đủ ASCII/RTU trên TCP/UDP với split frame và timeout. |
| 7 | Kết nối | RTU/ASCII over UDP/IP | Đóng gói RTU/ASCII trong UDP | Cần mở rộng driver | P0 | Partial · Có các transport đóng gói. Cần test đủ ASCII/RTU trên TCP/UDP với split frame và timeout. |
| 8 | Kết nối | RTS toggle | Điều khiển RTS cho RS-232/485 converter; pre/post delay | Cần mở rộng serial adapter | P0 | Partial · Đã kiểm tra mapping và adapter giả. Cần đo tín hiệu trên converter thật. |
| 9 | Kết nối | DSR/CTS/DTR | Flow control, DTR enable | Cần mở rộng serial adapter | P0 | Partial · Đã kiểm tra mapping và adapter giả. Cần đo tín hiệu trên converter thật. |
| 10 | Kết nối | Remove echo | Loại bỏ echo của converter | Cần mở rộng serial adapter | P0 | Partial · Đã kiểm tra mapping và adapter giả. Cần đo tín hiệu trên converter thật. |
| 11 | Kết nối | Timeout/retry/reconnect | Response timeout 50–100000 ms; delay 0–1000 ms; reconnect | App `LinkWorker` + driver options | P0 | Partial · Đã test timeout và queue. Cần test backoff qua nhiều lần mất link. |
| 12 | Kết nối | Nhiều connection | Nhiều COM/TCP cùng lúc | App quản lý nhiều `ModbusSession` | P0 | Done · Hai TCP slave, workspace round-trip và disconnect độc lập. |
| 13 | FC | FC01 Read Coils | Tối đa 2000 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 14 | FC | FC02 Read Discrete Inputs | Tối đa 2000 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 15 | FC | FC03 Read Holding Registers | Tối đa 125 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 16 | FC | FC04 Read Input Registers | Tối đa 125 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 17 | FC | FC05 Write Single Coil | 1 coil | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 18 | FC | FC06 Write Single Register | 1 register | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 19 | FC | FC08 Diagnostics | Serial; sub-function | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 20 | FC | FC11 Get Comm Event Counter | Serial | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 21 | FC | FC15 Write Multiple Coils | Tối đa 1968 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 22 | FC | FC16 Write Multiple Registers | Tối đa 123 | Driver có | P0 | Done · EndToEndSlaveTests và test giới hạn địa chỉ. |
| 23 | FC | FC17 Report Server ID | Serial | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 24 | FC | FC22 Mask Write Register | AND/OR mask | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 25 | FC | FC23 Read/Write Multiple Registers | Read ≤125, write ≤121 | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 26 | FC | FC43/14 Read Device Identification | Object ID, read device ID | Mở rộng driver | P0 | Done · TCP end-to-end và vector PDU/ADU qua RTU/ASCII master với adapter giả. |
| 27 | Cửa sổ | MDI đa cửa sổ | Nhiều cửa sổ dữ liệu con; cascade/tile; minimize/maximize trong parent | WinForms MDI hoặc WPF docking tương đương | P0 | Partial · Có luồng WinForms. Cần kiểm tra MDI, phím tắt và bố trí cửa sổ trên desktop. |
| 28 | Cửa sổ | New window | Ctrl+N, menu File → New, toolbar | Giống MP | P0 | Partial · Có luồng WinForms. Cần kiểm tra MDI, phím tắt và bố trí cửa sổ trên desktop. |
| 29 | Cửa sổ | Data window | Mỗi cửa sổ: slave ID, function, address, quantity, scan rate | Giống MP | P0 | Partial · Có luồng WinForms. Cần kiểm tra MDI, phím tắt và bố trí cửa sổ trên desktop. |
| 30 | Định nghĩa | Slave ID | 1–255; 0 cho broadcast TCP/UDP | Giống MP | P0 | Done · Peer TCP im lặng và adapter RTU/ASCII xác nhận đường gửi broadcast. |
| 31 | Định nghĩa | Function code | 01–04 đọc; 05/06/15/16 ghi; các FC chẩn đoán | Giống MP | P0 | Partial · Có chọn function và extended dialog. Cần đối chiếu workflow giao diện. |
| 32 | Định nghĩa | Address | Protocol base 0; 0–65535 | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 33 | Định nghĩa | Quantity | Theo giới hạn FC | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 34 | Định nghĩa | Scan rate | 0–3.600.000 ms; 0 = không poll | Giống MP | P0 | Partial · Có scheduler và Read Once. Cần test biên scan rate và disable/resume trong UI. |
| 35 | Định nghĩa | Read/Write disabled | Tạm dừng nhưng vẫn Read/Write once (F6) | Giống MP | P0 | Partial · Có scheduler và Read Once. Cần test biên scan rate và disable/resume trong UI. |
| 36 | Định nghĩa | Disable on error | Tự dừng khi lỗi | Giống MP | P0 | Partial · Có scheduler và Read Once. Cần test biên scan rate và disable/resume trong UI. |
| 37 | Định nghĩa | Hide name columns | Ẩn cột tên | Giống MP | P0 | Partial · Đã có trên grid. Cần kiểm tra thao tác clipboard và tùy chọn hàng/cột. |
| 38 | Định nghĩa | Address in cell | Hiện `2000 = 00000` trong ô | Giống MP | P0 | Partial · Đã có trên grid. Cần kiểm tra thao tác clipboard và tùy chọn hàng/cột. |
| 39 | Định nghĩa | PLC addresses (Base 1) | Hiển thị 40001/30001… | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 40 | Định nghĩa | 6-digit addresses | 400101 → 100 | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 41 | Định nghĩa | Enron/Daniel mode | 32-bit tại 4x5001–5999, 4x7001–7999 | Giống MP | P0 | Partial · Đã test dải địa chỉ. Cần đối chiếu đọc/ghi với thiết bị Enron. |
| 42 | Định nghĩa | Rows | Số dòng hiển thị | Giống MP | P0 | Partial · Đã có trên grid. Cần kiểm tra thao tác clipboard và tùy chọn hàng/cột. |
| 43 | Hiển thị | Alias/name cells | Nhập text, copy/paste Excel | Giống MP | P0 | Partial · Đã có trên grid. Cần kiểm tra thao tác clipboard và tùy chọn hàng/cột. |
| 44 | Hiển thị | 28 display formats | 16-bit signed/unsigned/hex/binary/ASCII; 32/64-bit 4 word order; float/double | Giống MP | P0 | Done · DisplayAndAddressTests và ValueCodecTests. |
| 45 | Hiển thị | Format per cell | Chọn ô → format | Giống MP | P0 | Partial · Có format theo ô và lưu workspace. Cần test vùng chọn hỗn hợp trong UI. |
| 46 | Hiển thị | Font selection | Chọn font/size cho ô | Giống MP | P0 | Done · Test WinForms kiểm tra font sau khi lọc. Workspace test kiểm tra lưu font. |
| 47 | Hiển thị | Scaling | Tuyến tính 2 điểm, precision; chỉ integer 16/32 | Giống MP | P0 | Done · DisplayAndAddressTests và ValueCodecTests. |
| 48 | Hiển thị | Value names | File text `0=...`; import/export; enable | Giống MP | P0 | Done · Có UI, test map qua text, rule/bitwise và cấu hình màu qua workspace. |
| 49 | Hiển thị | Conditional colors | Normal + rule 1 + rule 2; 7 toán tử; AND 16-bit | Giống MP | P0 | Done · Có UI, test map qua text, rule/bitwise và cấu hình màu qua workspace. |
| 50 | Hiển thị | Copy/paste | Clipboard/Excel | Giống MP | P0 | Partial · Có copy TSV, paste tên/giá trị và WritePlanner. Cần thử vùng chọn nhiều cột từ Excel. |
| 51 | Hiển thị | Print/print preview | In bảng giá trị | Giống MP | P0 | Partial · Đã có luồng thao tác. Cần test print preview, nhập liệu và chu kỳ simulation trên desktop. |
| 52 | Ghi | Write dialog | Double-click/gõ số → dialog; chọn FC; “Close dialog on Response OK” | Giống MP | P0 | Partial · Đã có luồng thao tác. Cần test print preview, nhập liệu và chu kỳ simulation trên desktop. |
| 53 | Ghi | Write multiple | Chọn nhiều register/coil → ghi một lần | Giống MP | P0 | Done · Năm coil hoặc register trong một transaction, test từ planner tới TCP slave. |
| 54 | Ghi | Broadcast | Slave ID 0; không chờ response | Giống MP | P0 | Done · Peer TCP im lặng và adapter RTU/ASCII xác nhận đường gửi broadcast. |
| 55 | Ghi | Dynamic write simulation | Tự động thay đổi giá trị (v14) | Giống MP | P0 | Partial · Đã có luồng thao tác. Cần test print preview, nhập liệu và chu kỳ simulation trên desktop. |
| 56 | Workspace | Save/open workspace `.mbw` | Lưu layout, connection, chart settings | Định dạng tương đương `.dbipoll` | P0 | Done · WorkspaceAndLoggingTests kiểm tra định dạng DBI, kết nối và cấu hình hiển thị. |
| 57 | Workspace | Data window `.mbp` | Lưu định nghĩa, tên, format, scaling, màu | Định dạng tương đương `.dbipollwin` | P0 | Done · WorkspaceAndLoggingTests kiểm tra định dạng DBI, kết nối và cấu hình hiển thị. |
| 58 | Workspace | Export CSV | Comma/semicolon/tab | Giống MP | P0 | Done · UI chọn delimiter, test comma, semicolon và tab. |
| 59 | Workspace | Export to Modbus Slave `.mbs` | Xuất names/values/formatting | P1 (companion Slave app) | P1 | P1 · Theo dõi riêng. |
| 60 | Log | Text logging | Fixed/comma/tab; mỗi lần đọc hoặc theo giây | Giống MP | P0 | Done · TextLogService và test file log có header, dedup và giá trị. |
| 61 | Log | Log options | On change, errors, address, date, ms, header, append, flush, midnight file | Giống MP | P0 | Partial · Đã lưu các tùy chọn. Cần kiểm tra append qua thời điểm đổi ngày. |
| 62 | Log | Excel logging | Ghi trực tiếp Excel; mỗi cửa sổ một sheet | Dùng OpenXML/ClosedXML hoặc Excel interop | P0 | Done · Flush định kỳ và atomic, test trước Dispose, Excel desktop đọc số B2. |
| 63 | Chart | Real-time chart | 12 series; link cell → chart | Giống MP | P0 | Done · Test 12 series, giới hạn, màu, axis, offset, visibility và workspace round-trip. |
| 64 | Chart | Chart settings | Color, right Y axis, title, offset, visible, white background | Giống MP | P0 | Done · Test 12 series, giới hạn, màu, axis, offset, visibility và workspace round-trip. |
| 65 | Chart | Chart modes | Stop/Restart/Continue/Auto pan | Giống MP | P0 | Partial · Có điều khiển chart. Cần test pan/zoom, stop/restart và export trên desktop. |
| 66 | Chart | Zoom/pan/export | Chuột trái zoom, phải pan; CSV/PNG; min/max/avg | Giống MP | P0 | Partial · Có điều khiển chart. Cần test pan/zoom, stop/restart và export trên desktop. |
| 67 | Traffic | Communication traffic | Tx/Rx, stop/clear/save/copy/log/stop on error | Giống MP | P0 | Partial · TCP có test traffic, serial có hook tại adapter. Cần đối chiếu capture vật lý và stop-on-error. |
| 68 | Test | Test Center | Raw string, comment `//`, list, open/save, clear, add CRC/LRC, ASCII/TCP | Giống MP | P0 | Partial · Có raw PDU/ADU và test frame. Cần chạy danh sách lệnh qua Test Center trên desktop. |
| 69 | Scan | Address Scan | Alt+A; quét dải địa chỉ; export | Giống MP | P0 | Partial · Có scan và progress. Cần test hai tab, cancel và export trong UI. |
| 70 | Scan | Slave Scan | Quét dải slave ID; export | Giống MP | P0 | Partial · Có scan và progress. Cần test hai tab, cancel và export trong UI. |
| 71 | Automation | OLE/COM Automation | `Application`/`Document`; read/write; properties; arrays; formats; colors; save | COM interop .NET | P0 | Partial · PowerShell x64 kích hoạt và đọc/ghi được. Cần kiểm tra VBA, mảng và Office x86. |
| 72 | Trợ giúp | Context help | F1, Shift+F1 | Giống MP | P0 | Partial · Có F1, Shift+F1 và help theo dialog. Cần kiểm tra chọn control bằng chuột ở từng dialog. |
| 73 | Khác | Broadcast | ID 0 | Giống MP | P0 | Done · Peer TCP im lặng và adapter RTU/ASCII xác nhận đường gửi broadcast. |
| 74 | Khác | Address base 0/1 | Tùy chọn | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 75 | Khác | 6-digit | Hỗ trợ | Giống MP | P0 | Done · DisplayAndAddressTests và TcpValidationTests. |
| 76 | Khác | Performance | >2000 TCP transaction/s; thao tác nhanh | Mục tiêu tương đương trên loopback | P0 | Done · Release loopback đạt 14.333 FC03/s khi đọc một register. Grid lọc 2.000 hàng dưới 2 giây. |
| 77 | Khác | Modbus/TCP Security | TLS | Mở rộng driver | P0 | Partial · Có TLS và client certificate. Cần test CA, từ chối cert sai và peer TLS. |
| 78 | Khác | Windows 10/11 | Chạy ổn định | .NET 8 WinForms/WPF | P0 | Partial · Đã build và test trên Windows hiện tại. Cần xác nhận thêm trên Windows 10/11. |

---

## 2. Chi tiết hành vi cần “y chang”

### 2.1. Menu

| Menu | Mục |
|---|---|
| File | New, Open, Save, Save As, Save Workspace, Open Workspace, Print, Print Preview, Export CSV, Export to Modbus Slave, Exit |
| Connection | Connect (F3), Disconnect, Recent connections |
| Setup | Read/Write Definition (F8), Log (Alt+L), Excel Log (Alt+X), Logging Off (Alt+O) |
| Display | Format, Font, Colors, Scaling, Value Names, Real Time Chart, Communication, Address in Cell, PLC Addresses |
| Function | Test Center (Alt+T), Address Scan (Alt+A), Slave Scan, Diagnostics |
| Help | Help (F1), Context Help (Shift+F1), About |

### 2.2. Dialog `Read/Write Definition`

Các trường và hành vi:

- Slave ID (1–255; 0 cho TCP/UDP broadcast).
- Function: 01, 02, 03, 04, 05, 06, 15, 16 (và FC mở rộng ở dialog riêng).
- Address (base 0).
- Quantity.
- Scan Rate (0–3.600.000 ms).
- Read/Write Disabled.
- Disable on error.
- Hide Name Columns.
- Address in Cell.
- PLC Addresses (Base 1).
- Enron/Daniel Mode.
- Rows.
- Nút OK/Cancel; F1 context help.

### 2.3. Dialog `Write`

- Hiển thị giá trị hiện tại, giá trị mới.
- Chọn function write (05/06/15/16).
- Checkbox “Close dialog on Response OK”.
- Nút Write/Cancel; hiển thị response/exception.
- Double-click ô hoặc gõ số mở dialog.

### 2.4. Data grid

- Cột Name/Alias, Address, Value (và có thể Raw/Quality/Unit).
- Format per cell; font per cell; scaling; conditional colors; value names.
- Address in cell; hide name columns; rows.
- Copy/paste; print/preview.
- Status line hiển thị exception/error.

### 2.5. Workspace

- `.mbw` lưu toàn bộ cửa sổ, connection, chart.
- `.mbp` lưu một cửa sổ.
- Mở workspace mở lại đúng layout/vị trí.
- Export CSV và `.mbs`.

### 2.6. Logging

- Text file: fixed/comma/tab; mỗi lần đọc hoặc theo giây; on change; errors; address; date; ms; header; append; flush; midnight file.
- Excel: sheet riêng cho mỗi cửa sổ; giới hạn dòng; header.
- Start on OK; start when workspace opened; stop logging.

### 2.7. Chart

- 12 series; link cell; left/right Y; color/title/offset/visible/white background.
- Modes Stop/Restart/Continue/Auto pan.
- Zoom/pan; export CSV/PNG; min/max/avg.

### 2.8. Traffic

- Chỉ traffic của app; Tx/Rx; stop/clear/save/copy/log/stop on error.

### 2.9. Test Center

- Nhập chuỗi hex; comment `//`; add to list; open/save list; clear; add CRC/LRC; CRLF ASCII; Tx/Rx hex; copy.

### 2.10. Scan

- Address Scan: quét từng địa chỉ; kết quả list; export; cảnh báo 65535 địa chỉ lâu.
- Slave Scan: quét dải ID; list; export.

### 2.11. OLE/COM Automation

Cần cung cấp bề mặt tương đương:

- `Application` object: Connection, IPAddress, ServerPort, ConnectTimeout, ResponseTimeout, DelayBetweenPolls, SerialPort, BaudRate, DataBits, Parity, StopBits, Mode, OpenConnection, CloseConnection, ShowCommunicationTraffic.
- `Document` object: ReadCoils, ReadDiscreteInputs, ReadHoldingRegisters, ReadInputRegisters, WriteSingleCoil, WriteSingleRegister, WriteMultipleCoils, WriteMultipleRegisters, ShowWindow, Rows, EnableRefresh, SetFormat, SetName, ResizeAllColumns, ResizeWindow, Save, ReadResult.
- Data arrays: SRegisters, URegisters, Floats, Doubles, Ints_32, UInts_32, Ints_64, UInts_64, Coils.
- ByteOrder, SetFormat, GetFormat, FormatAll.
- Conditional colors: ColorsSetColors, ColorsSetRules, ColorsClear, ColorsUpdateCell.
- Workspace save/open.

> Có thể dùng ProgID `DBIModbusPoll.Application` / `DBIModbusPoll.Document`; nếu muốn tương thích mã VBA hiện có, cung cấp alias `Mbpoll.Application`/`Mbpoll.Document` (chỉ khi không xung đột với Modbus Poll đã cài).

### 2.12. Phím tắt

| Phím | Chức năng |
|---|---|
| F3 | Connection Setup |
| F8 | Read/Write Definition |
| F6 | Read/Write once |
| Ctrl+N | New window |
| Alt+A | Address Scan |
| Alt+T | Test Center |
| Alt+L | Log Setup |
| Alt+O | Stop logging |
| Alt+R | Real Time Chart |
| Alt+Shift+C | Conditional Colors |
| Ctrl+Shift+S | Scaling |
| Ctrl+Shift+V | Value Names |
| F1 / Shift+F1 | Help / Context help |

---

## 3. Khác biệt được phép (không làm giảm parity)

1. **Engine**: dùng `DBI.Drivers.Modbus` thay vì engine C++ của Modbus Poll.
2. **Định dạng file**: `.dbipoll`/`.dbipollwin` thay `.mbw`/`.mbp`; có import/export chuyển đổi nếu cần.
3. **UI framework**: WinForms .NET 8 (khuyến nghị) hoặc WPF; bố cục/menu/dialog giống MP.
4. **Excel logging**: dùng OpenXML/ClosedXML, không bắt buộc cài Excel; hành vi tương đương.
5. **OLE/COM**: ProgID DBI; có alias tương thích nếu cần.
6. **DBI extras** (device profile, write safety, diagnostics, API/CLI) là **tùy chọn**, không thay đổi hành vi mặc định của MP.
7. **Slave simulator** là companion app, không trộn vào master.

---

## 4. Thứ tự triển khai parity

| Giai đoạn | Nội dung | Kết quả |
|---|---|---|
| P0.1 | Driver P0: options timeout, response validation, raw PDU/traffic, FC43/14, exception mapping, ASCII LRC | Driver đủ nền |
| P0.2 | Serial/TCP/ASCII + FC01–06/0F/10; MDI; Read/Write Definition; grid; 28 format; workspace | Đọc/ghi cơ bản giống MP |
| P0.3 | Write dialog; scaling/colors/value names/font; log text/Excel; traffic; Test Center; scan | Parity chức năng chính |
| P0.4 | Chart; OLE/COM; print; TLS/UDP/over TCP; FC08/11/17/22/23; dynamic write simulation | Parity đầy đủ |
| P1 | Slave companion; device profile; write safety/audit; diagnostics; API/CLI | Bổ sung DBI |
| P2 | Historian, alarm, multi-device dashboard, MQTT/OPC UA | Mở rộng |

---

## 5. Companion Slave (P1)

Không thuộc parity Modbus Poll, nhưng theo quyết định của DBI:

| # | Tính năng | Hành vi | Ưu tiên |
|---|---|---|---|
| S1 | TCP/RTU/ASCII server | Nhiều unit ID; port/serial cấu hình | P1 |
| S2 | Data windows | Coils, discrete inputs, holding/input registers; alias/format | P1 |
| S3 | Value simulation | Sửa tay, ramp, random, sin; giữ giá trị khi master ghi | P1 |
| S4 | Exception/latency | Giả lập exception 01–0B, timeout, delay | P1 |
| S5 | Import/export | CSV/JSON/profile; mở `.mbs` từ master | P1 |
| S6 | Traffic/log | Request/response, log file, thống kê | P1 |

---

## 6. Tiêu chí “y chang”

Bản parity 1.0 được coi là đạt khi:

1. Mọi mục P0 trong bảng trên hoạt động, có test.
2. Menu/dialog/phím tắt chính giống MP (có thể khác ngôn ngữ hiển thị).
3. Có thể mở workspace, tạo nhiều cửa sổ, đọc/ghi, log, chart, scan, test center, traffic, OLE như MP.
4. Kết quả đọc/ghi/format/scaling/colors khớp golden vector và đối chiếu với MP trên cùng thiết bị/simulator.
5. Không có tính năng MP nào bị thiếu hoặc bị thay đổi hành vi mặc định.
