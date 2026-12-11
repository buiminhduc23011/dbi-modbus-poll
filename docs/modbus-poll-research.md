# Khảo sát phần mềm Modbus Poll

> Mục đích: làm cơ sở cho đặc tả **DBI Modbus Poll**. Tài liệu này tổng hợp kiến trúc, danh mục chức năng, điểm mạnh/điểm yếu của Modbus Poll và các bài học có thể áp dụng cho DBI.
>
> Thời điểm khảo sát: 11/12/2026. Nguồn chính: tài liệu người dùng và trang sản phẩm của Witte Software (xem mục 9).
>
> **Định hướng đã chốt:** DBI sẽ **làm y chang Modbus Poll** (parity 1:1) trên Windows desktop .NET 8, dùng `DBI.Drivers.Modbus`; companion Modbus Slave app triển khai sau. Xem [`modbus-poll-parity-matrix.md`](modbus-poll-parity-matrix.md).

---

## 1. Tổng quan

**Modbus Poll** là phần mềm **Modbus master/client simulator** thương mại của Witte Software, ra đời từ năm 2002 và được dùng rộng rãi trong công nghiệp để:

- Kiểm thử giao diện Modbus của thiết bị slave/server.
- Đọc, sửa thanh ghi (register) và coil trên thiết bị thật.
- Ghi log dữ liệu từ thiết bị.
- Gỡ lỗi mạng Modbus tại hiện trường.
- Kiểm tra tuân thủ giao thức (protocol compliance).

Đây là công cụ **master-only**; phần mềm đóng vai trò slave là sản phẩm riêng **Modbus Slave** cùng hãng.

### 1.1. Thông tin sản phẩm

| Thuộc tính | Giá trị |
|---|---|
| Nhà phát triển | Witte Software |
| Phiên bản khảo sát | 14.x (bản tải 14.1.0 build 2637; tài liệu người dùng cập nhật 06/05/2026) |
| Nền tảng | Windows 7/10/11 (bản 64-bit x64, ARM64 và 32-bit x86) |
| Giấy phép | Thương mại, dùng thử 30 ngày; bản demo giới hạn kết nối 10 phút |
| Kiến trúc UI | Multiple Document Interface (MDI), nhiều cửa sổ dữ liệu |
| Ngôn ngữ lập trình | C++ native (theo công bố của hãng) |
| Định dạng workspace | `.mbw` (workspace), `.mbp` (cửa sổ dữ liệu) |
| Tự động hóa | OLE Automation/COM (VBA, Python qua `win32com`) |

### 1.2. Định vị

Modbus Poll không phải SCADA/HMI. Nó là công cụ **test & debug** giao thức, tối ưu cho thao tác nhanh, xem dữ liệu thô, ghi giá trị và kiểm tra phản hồi. Các sản phẩm liên quan:

- **Modbus Slave** — giả lập thiết bị slave.
- **Modbus Poll** — master/client.
- **Modbus Simulator** (bản mới) — giả lập nhiều slave/thiết bị.

---

## 2. Kiến trúc chức năng theo tài liệu người dùng

Modbus Poll tổ chức quanh các khái niệm:

```
Application
├── Connection (Serial / TCP / UDP / TLS / RTU-ASCII over TCP/UDP)
├── Workspace (.mbw)
│   ├── Data Window 1 (.mbp) ── Read/Write Definition (slave ID, function, address, quantity, scan rate)
│   ├── Data Window 2
│   └── ...
├── Display: formats, scaling, colors, value names, chart
├── Functions: Test Center, Address Scan, Slave Scan, Diagnostics
├── Logging: text file / Excel
├── Traffic Monitor
└── Automation (OLE/COM)
```

Mỗi **data window** tương ứng một vùng dữ liệu (block) của một slave ID và một function code. Người dùng có thể mở nhiều cửa sổ cho nhiều slave/vùng dữ liệu cùng lúc, mỗi cửa sổ có chu kỳ poll riêng.

---

## 3. Danh mục chức năng chi tiết

### 3.1. Kết nối (Connections)

Modbus Poll hỗ trợ 6 nhóm kết nối:

| Nhóm | Mô tả | Cổng mặc định |
|---|---|---|
| Serial | Modbus RTU hoặc ASCII qua RS-232/RS-485 (dùng bộ chuyển USB-RS485) | — |
| Modbus TCP/IP | Chuẩn Modbus TCP qua Ethernet | 502 |
| Modbus/TCP Security | Modbus TCP có TLS | 802 |
| Modbus UDP/IP | Modbus TCP-like qua UDP | 502 |
| Modbus RTU/ASCII over TCP/IP | Khung RTU/ASCII đóng gói trong TCP | 502 |
| Modbus RTU/ASCII over UDP/IP | Khung RTU/ASCII đóng gói trong UDP | 502 |

Tham số serial:

- Mode RTU/ASCII; baud rate (300–921600, hỗ trợ custom); data bits 7/8; parity None/Odd/Even; stop bits 1/2.
- Response timeout (mặc định 1000 ms).
- Delay between polls (mặc định 20 ms; khuyến nghị ≥20 ms cho RS-485 nhiều slave).
- RTS toggle cho bộ chuyển RS-232/RS-485 không tự động đổi hướng.
- Điều khiển luồng DSR/CTS, DTR, xóa echo (remove echo).

Tham số Ethernet:

- IP address/hostname, port, connect timeout, IPv4/IPv6.
- Kết nối TCP dạng client; không có chế độ listen.

### 3.2. Function code hỗ trợ

| FC | Tên | Loại |
|---|---|---|
| 01 (0x01) | Read Coils | Đọc |
| 02 (0x02) | Read Discrete Inputs | Đọc |
| 03 (0x03) | Read Holding Registers | Đọc |
| 04 (0x04) | Read Input Registers | Đọc |
| 05 (0x05) | Write Single Coil | Ghi |
| 06 (0x06) | Write Single Register | Ghi |
| 08 (0x08) | Diagnostics | Chẩn đoán (serial) |
| 11 (0x0B) | Get Comm Event Counter | Chẩn đoán (serial) |
| 15 (0x0F) | Write Multiple Coils | Ghi |
| 16 (0x10) | Write Multiple Registers | Ghi |
| 17 (0x11) | Report Server ID | Chẩn đoán (serial) |
| 22 (0x16) | Mask Write Register | Ghi |
| 23 (0x17) | Read/Write Multiple Registers | Đọc + ghi |
| 43/14 (0x2B/0x0E) | Read Device Identification | Nhận diện thiết bị |

Giới hạn theo chuẩn Modbus:

- FC01/02: tối đa 2000 coil/input mỗi request.
- FC03/04: tối đa 125 register mỗi request.
- FC0F: tối đa 1968 coil mỗi request.
- FC10: tối đa 123 register mỗi request.
- FC17: đọc tối đa 125, ghi tối đa 121 register mỗi request.

Modbus Poll công bố đọc/ghi tới 125 register và 2000 input/coil mỗi lần.

### 3.3. Định nghĩa đọc/ghi (Read/Write Definition)

Mỗi cửa sổ dữ liệu được cấu hình bởi:

- **Slave ID** 1–255 (chuẩn nói 247; ID 0 dùng cho broadcast hoặc TCP/UDP trực tiếp).
- **Function code** đọc (01–04) hoặc ghi (05/06/15/16).
- **Address** — Modbus Poll dùng địa chỉ protocol base 0 (0–65535).
- **Quantity** — số lượng register/coil.
- **Scan rate** 0–3.600.000 ms; 0 nghĩa là không tự động poll.
- **Read/Write Disabled** — tạm dừng poll nhưng vẫn có thể gửi một lần bằng nút "Read/Write once" (F6).
- **Disable on error** — tự dừng khi gặp lỗi.
- **Rows** — số dòng hiển thị.
- **Address in Cell** — hiện địa chỉ trong ô giá trị.
- **PLC Addresses (Base 1)** — hiển thị theo địa chỉ thiết bị (40001, 30001…).
- **Enron/Daniel Mode** — hỗ trợ vendor extension cho dữ liệu 32-bit.

Cách quy đổi địa chỉ:

| Thiết bị | Protocol base 0 | Function |
|---|---|---|
| 00001–09999 | address − 1 | 01 Coils |
| 10001–19999 | address − 10001 | 02 Discrete Inputs |
| 30001–39999 | address − 30001 | 04 Input Registers |
| 40001–49999 | address − 40001 | 03 Holding Registers |
| 6 chữ số (400101…) | bỏ chữ số đầu, trừ 1 | 03 Holding Registers |

### 3.4. Hiển thị dữ liệu

- Giao diện bảng (grid), mỗi dòng là một địa chỉ; có cột tên/alias, giá trị, địa chỉ.
- **28 định dạng hiển thị**, gán riêng cho từng ô:
  - 16-bit: signed, unsigned, hex, binary, ASCII-hex.
  - 32-bit signed/unsigned integer: 4 thứ tự word/byte (Big-endian, Little-endian, Big-endian byte swap, Little-endian byte swap).
  - 64-bit signed/unsigned integer: 4 thứ tự.
  - 32-bit float: 4 thứ tự.
  - 64-bit double: 4 thứ tự.
- **Scaling** tuyến tính 2 điểm (X1,Y1)-(X2,Y2), số chữ số thập phân; chỉ áp dụng cho integer 16/32-bit.
- **Value Names** — file text ánh xạ giá trị số sang nhãn (ví dụ `0=Autotuning`, `1=DC injection`).
- **Conditional Colors** — 3 bộ màu (normal, rule 1, rule 2), 7 toán tử: không dùng, bằng, lớn hơn, nhỏ hơn, ≥, ≤, AND bitwise (chỉ 16-bit).
- **Font** tùy chọn theo ô.
- Copy/paste với Excel; in và print preview.
- Có thể nhập trực tiếp số vào ô để mở dialog ghi.

### 3.5. Ghi dữ liệu

- Double-click ô hoặc gõ số để mở dialog ghi.
- Chọn function code ghi (05/06/15/16).
- Tùy chọn "Close dialog on Response OK" để ghi nhanh nhiều giá trị.
- Ghi nhiều register/coil cùng lúc.
- Hỗ trợ broadcast (slave ID 0) — không có phản hồi xác nhận.
- Không có cơ chế phân quyền, xác nhận hai bước hay read-back tự động.

### 3.6. Workspace

- Lưu toàn bộ bố cục cửa sổ, connection, chart settings vào file `.mbw`.
- Mỗi cửa sổ lưu thành `.mbp` (định nghĩa + tên ô + format + scaling + màu + value names).
- Mở workspace sẽ mở lại tất cả cửa sổ đúng vị trí.
- Xuất CSV (comma/semicolon/tab) và xuất sang định dạng Modbus Slave `.mbs`.

### 3.7. Ghi log dữ liệu

- Ghi ra text file, mỗi cửa sổ một file.
- Chế độ: mỗi lần đọc hoặc theo chu kỳ giây.
- Tùy chọn: chỉ ghi khi dữ liệu thay đổi, ghi lỗi, ghi địa chỉ, ghi ngày, mili-giây, delimiter cố định/comma/tab, header (tên cột, định nghĩa poll, tên log), append, flush ngay, tạo file mới lúc nửa đêm.
- Ghi trực tiếp vào Microsoft Excel (mỗi cửa sổ một sheet; giới hạn số dòng theo phiên bản Excel).
- Không có historian/query nội bộ.

### 3.8. Biểu đồ thời gian thực

- Tối đa 12 series trên một chart.
- Gán một ô giá trị vào series qua "Link to Chart".
- Cấu hình màu, trục Y trái/phải, title, offset, visibility, nền trắng.
- Trục X là số giây từ khi bắt đầu.
- Chế độ khi hết điểm: Stop at end, Restart at end, Continue, Auto Panning.
- Zoom bằng chuột trái kéo vùng; pan bằng chuột phải.
- Xuất series CSV hoặc PNG; thống kê số điểm/min/max/avg.

### 3.9. Communication Traffic

- Hiển thị traffic do chính Modbus Poll gửi/nhận (không phải packet sniffer toàn hệ thống).
- Nút Stop, Clear, Save, Copy, Log, Stop on Error.
- Không có bộ lọc/giải mã chuyên sâu.

### 3.10. Test Center

- Soạn chuỗi byte thô để gửi tới slave.
- Hỗ trợ chèn CRC (RTU) hoặc LRC (ASCII), thêm CRLF cho ASCII.
- Nhiều test string lưu trong danh sách, mở/save file, clear, add to list.
- Comment bằng `//`.
- Hiển thị Tx/Rx dạng hex.
- Ví dụ TCP: `00 00 00 00 00 06 01 03 00 00 00 0A`.
- Có thể tạm dừng các cửa sổ khác khi test.

### 3.11. Address Scan và Slave Scan

- **Address Scan (Alt+A):** quét từng địa chỉ trong một dải để tìm địa chỉ hợp lệ; kết quả dạng danh sách; xuất CSV; quét toàn bộ 65535 địa chỉ có thể rất lâu.
- **Slave Scan:** quét dải slave ID để phát hiện các slave đang online; đọc lần lượt từng ID.
- Không tự động nhận diện register map hay function code tối ưu.

### 3.12. Chẩn đoán và lỗi

- Hiển thị exception error trên status line.
- Có bảng mã lỗi Modbus và lỗi ứng dụng.
- Đếm Tx, lỗi; hiển thị "Disabled" khi tắt poll.
- Không có dashboard thống kê độ trễ, throughput, health score.

### 3.13. Tự động hóa OLE/COM

- Ứng dụng đóng vai trò Automation server với các object `Mbpoll.Application`, `Mbpoll.Document`.
- Hàm đọc: `ReadCoils`, `ReadDiscreteInputs`, `ReadHoldingRegisters`, `ReadInputRegisters`.
- Hàm ghi: `WriteSingleCoil`, `WriteSingleRegister`, `WriteMultipleCoils`, `WriteMultipleRegisters`.
- Thuộc tính kết nối: Connection, BaudRate, DataBits, Parity, StopBits, SerialPort, Mode, ResponseTimeout, DelayBetweenPolls, IPAddress, ServerPort, ConnectTimeout, IPVersion…
- Hàm dữ liệu: `SRegisters`, `URegisters`, `Floats`, `Doubles`, `Ints_32`, `UInts_32`, `Ints_64`, `UInts_64`, `Coils`, `ByteOrder`, `SetFormat`, `SetName`…
- Ví dụ cho Excel VBA và Python (`win32com.client`).
- Đây là API kiểu cũ, phụ thuộc Windows/COM; không có REST/CLI chính thức.

### 3.14. Tiện ích khác

- Context-sensitive help (F1, Shift+F1).
- Print/print preview.
- Broadcast ID 0.
- RTS toggle, DSR/CTS/DTR, remove echo.
- Hỗ trợ địa chỉ 6 chữ số.
- Enron/Daniel mode.
- Dynamic Write Simulation (từ v14).
- Giao diện tiếng Anh; không có bản địa hóa tiếng Việt chính thức.

---

## 4. Điểm mạnh

1. **Trưởng thành, ổn định**: hơn 20 năm phát triển, được dùng rộng rãi trong công nghiệp.
2. **Phủ giao thức rộng**: RTU, ASCII, TCP, UDP, RTU/ASCII over TCP/UDP, Modbus/TCP Security.
3. **Hiệu năng cao**: C++ native, công bố >2000 giao dịch TCP/IP mỗi giây, bộ nhớ thấp.
4. **Đầy đủ chức năng test**: raw frame, scan, traffic, chart, logging, automation.
5. **Linh hoạt hiển thị**: 28 format, scaling, conditional colors, value names, font.
6. **Workspace tốt**: lưu và mở lại toàn bộ bố cục, cấu hình.
7. **Hỗ trợ kỹ thuật và tài liệu đầy đủ**, phím tắt quen thuộc.

## 5. Điểm yếu / khoảng trống

1. **Chỉ Windows**, giao diện desktop kiểu cũ; không có web/mobile.
2. **Độc quyền, chi phí license**, bản demo bị giới hạn.
3. **Master-only**; muốn giả lập slave phải mua Modbus Slave.
4. **Automation lạc hậu**: OLE/COM, không có REST/WebSocket/CLI chuẩn; phụ thuộc Excel cho Excel logging.
5. **Thiếu an toàn ghi**: không phân quyền, không xác nhận hai bước, không read-back verify, không audit log. Rủi ro khi thao tác nhầm trên thiết bị production.
6. **Thiếu device profile/register map**: người dùng phải nhớ địa chỉ, tự đặt tên, tự cấu hình endianness/scaling cho từng ô.
7. **Chẩn đoán hạn chế**: không có dashboard latency/throughput/health, không có báo cáo tổng hợp.
8. **Không có alarm/historian**: log file rời rạc, không truy vấn lịch sử, không cảnh báo.
9. **Địa chỉ dễ nhầm**: base 0/base 1/PLC 4x/6 chữ số; người mới dễ đọc sai.
10. **Không có quản lý thiết bị/template**: mỗi workspace cấu hình thủ công, khó tái sử dụng.
11. **Không hỗ trợ Linux/macOS**, không có API để tích hợp CI/CD hoặc hệ thống DBI.
12. **UI/UX chưa tối ưu cho màn hình lớn, nhiều tag**, thiếu tìm kiếm/lọc nâng cao, thiếu dark mode.

---

## 6. So sánh nhanh với công cụ cùng loại

| Công cụ | Nền tảng | Giấy phép | Điểm mạnh | Hạn chế |
|---|---|---|---|---|
| **Modbus Poll** | Windows | Thương mại | Đầy đủ, nhanh, ổn định, nhiều protocol variant | Windows-only, OLE, thiếu an toàn ghi/profile |
| **QModMaster** | Windows/Linux | Open source (Qt) | Miễn phí, đọc/ghi cơ bản, traffic | Ít tính năng nâng cao, UI đơn giản, ít cập nhật |
| **Simply Modbus** | Windows | Thương mại | Dễ dùng, có master/slave | Hạn chế tự động hóa, ít format |
| **CAS Modbus Scanner** | Windows | Miễn phí/thương mại | Quét và hiển thị nhanh | Không mạnh về logging/chart |
| **Modbus Mechanic** | Cross-platform (Java) | Open source | Đa nền tảng, giao diện hiện đại | Hiệu năng/độ ổn định chưa bằng native |
| **mbpoll** | Linux/Windows CLI | Open source | Script/CI tốt, nhẹ | Không có GUI, ít trực quan |
| **pymodbus** | Python | Open source | Thư viện linh hoạt, test tự động | Phải viết code |
| **Modbus Slave** | Windows | Thương mại | Giả lập slave mạnh | Không phải master |

**Nhận xét:** Modbus Poll vẫn là chuẩn tham chiếu về độ phủ tính năng và hiệu năng. DBI không cần sao chép 100% mà nên đạt **parity các chức năng cốt lõi**, đồng thời bổ sung **profile thiết bị, an toàn ghi, chẩn đoán, API hiện đại và trải nghiệm tiếng Việt**.

---

## 7. Bài học và định hướng cho DBI Modbus Poll

### 7.1. Chức năng bắt buộc phải có (parity tối thiểu)

- Kết nối Serial RTU/ASCII + TCP client; timeout, retry, reconnect.
- Đọc/ghi FC01–06, 0F, 10; hiển thị 16/32/64-bit với đủ thứ tự word/byte.
- Nhiều cửa sổ/block, scan rate riêng, read-once, disable on error.
- Workspace lưu/mở; alias, scaling, conditional colors, value names.
- Log text/CSV; traffic monitor; address/slave scan; test center raw frame.
- Chart thời gian thực; export CSV/PNG.
- In/print preview; phím tắt; trợ giúp.

### 7.2. Khác biệt nên tạo cho DBI

| Ưu tiên | Tính năng | Lý do |
|---|---|---|
| Cao | **Device profile/register map DBI** | Giảm thao tác thủ công, tránh sai địa chỉ/endianness; tái sử dụng cho nhiều thiết bị |
| Cao | **An toàn ghi**: write-enable, xác nhận, read-back, audit, phân quyền | Bảo vệ thiết bị production |
| Cao | **Dashboard chẩn đoán**: latency, throughput, error breakdown, health | Rút ngắn thời gian debug tại hiện trường |
| Cao | **API/CLI hiện đại** (REST/WS + CLI) | Tích hợp CI/CD, tự động hóa test, kết nối hệ thống DBI |
| Trung bình | **Alarm + historian SQLite** | Theo dõi và truy vấn dữ liệu dài hạn |
| Trung bình | **Multi-device dashboard** | Quan sát nhiều thiết bị DBI cùng lúc |
| Trung bình | **So sánh/backup-restore cấu hình thiết bị** | Dịch vụ hiện trường, clone cấu hình |
| Thấp | **Đa nền tảng** (Windows trước, Linux/macOS sau) | Không ưu tiên trong parity 1.0 |
| Trung bình | **Slave simulator** | Companion app P1, dùng chung protocol core |
| Thấp | **MQTT/OPC UA bridge** | Tích hợp hệ thống giám sát DBI ở giai đoạn sau |

### 7.3. Nguyên tắc kế thừa có chọn lọc

- Giữ mô hình **workspace + nhiều block độc lập** vì đã được chứng minh hiệu quả.
- Giữ **raw frame/test center** vì kỹ sư phát triển thiết bị rất cần.
- Giữ **address base 0/1 và quy đổi 4x/3x** nhưng phải hiển thị **song song** để tránh nhầm.
- Giữ **OLE/COM** để tương thích VBA/Python như Modbus Poll; bổ sung **REST/WebSocket + CLI** cho tự động hóa hiện đại.
- Không kế thừa Excel logging trực tiếp; thay bằng **CSV/XLSX export** ổn định hơn.
- Bổ sung **quality flag** cho từng giá trị (Good/Bad/Stale/Timeout/Exception) — Modbus Poll không thể hiện rõ.

---

## 8. Bảng đối chiếu parity đề xuất

| Nhóm chức năng | Modbus Poll | DBI parity | DBI P1/P2 | Ghi chú |
|---|---|---|---|---|
| Serial RTU/ASCII | Có | Có | — | Bắt buộc |
| TCP client | Có | Có | — | Bắt buộc |
| UDP | Có | Có | — | Bắt buộc parity |
| RTU/ASCII over TCP/UDP | Có | Có | — | Bắt buộc parity |
| Modbus/TCP Security (TLS) | Có | Có | — | Bắt buộc parity |
| Đọc/ghi FC01–06, 0F, 10 | Có | Có | — | Bắt buộc |
| FC08/0B/11/16/17/2B/0E | Có | Có | — | Bắt buộc parity |
| Nhiều cửa sổ/block | Có | Có | — | MDI giống MP |
| Address base 0/1, 4x/3x | Có | Có | — | Hiển thị song song |
| 28 display formats | Có | Có | — | Bắt buộc |
| Scaling, colors, value names | Có | Có | — | Bắt buộc |
| Workspace save/open | Có | Có | — | JSON, có autosave |
| Log text/CSV | Có | Có | — | Kèm quality/timestamp |
| Excel logging | Có | Có | — | OpenXML/ClosedXML, không bắt buộc Excel |
| Chart 12 series | Có | Có | — | Bắt buộc parity |
| Traffic monitor | Có | Có | — | Có decode/filter |
| Test Center | Có | Có | — | Raw frame + CRC/LRC |
| Address/Slave scan | Có | Có | — | Bắt buộc parity |
| OLE/COM automation | Có | Có | — | Giữ để tương thích VBA/Python; bổ sung REST/CLI |
| CLI/API | Không | — | P1 | Khác biệt DBI |
| Device profile | Không | — | P1 | DBI extra, không ảnh hưởng parity |
| Write safety/audit | Không | — | P1 | DBI extra tùy chọn |
| Diagnostics dashboard | Hạn chế | Có counters cơ bản | P1 đầy đủ | Counters parity; dashboard extra |
| Alarms/historian | Không | — | P2 | Mở rộng |
| Multi-device dashboard | Không | — | P2 | Mở rộng |
| Linux/macOS | Không | — | P2 | Không ưu tiên parity 1.0 |
| Slave simulator | Sản phẩm riêng | — | P1 | Companion app dùng chung core |

---

## 9. Nguồn tham khảo

1. Witte Software — Modbus Poll product page: <https://www.modbustools.com/modbus_poll.html>
2. Witte Software — Modbus Poll User Manual (cập nhật 06/05/2026): <https://www.modbustools.com/mbpoll-user-manual.html>
3. Witte Software — Display formats: <https://www.modbustools.com/poll_display_formats.html>
4. Witte Software — Quick start: <https://www.modbustools.com/quickstart.html>
5. Witte Software — Download & release notes: <https://www.modbustools.com/download.html>, <https://www.modbustools.com/ModPollChangeLog.txt>
6. Witte Software — Modbus Slave User Manual (tham chiếu tính năng song song): <https://www.modbustools.com/mbslave-user-manual.html>
7. Modbus Organization — Modbus specifications: <https://www.modbus.org/specs.php>
8. Modbus Application Protocol Specification V1.1b3; Modbus over Serial Line V1.02; Modbus Messaging on TCP/IP V1.0b.
9. QModMaster (open source): <https://github.com/3cky/qmodmaster>
10. pymodbus: <https://github.com/pymodbus-dev/pymodbus>
11. Modbus Mechanic: <https://github.com/SciManBot/ModbusMechanic>
12. mbpoll CLI: <https://github.com/epsilonrt/mbpoll>

---

## 10. Kết luận

Modbus Poll là **chuẩn tham chiếu về chức năng** nhưng đã lạc hậu ở nền tảng, an toàn ghi, quản lý thiết bị, chẩn đoán, tự động hóa hiện đại và trải nghiệm. Theo chỉ đạo **“làm y chang Modbus Poll”**, DBI Modbus Poll sẽ:

1. **Đạt parity 1:1** toàn bộ chức năng P0 (không cắt bớt), giữ menu/dialog/phím tắt/hành vi.
2. **Dùng lại `DBI.Drivers.Modbus`** làm protocol core; mở rộng các khoảng trống P0.
3. **Windows desktop .NET 8 + WinForms** để giữ MDI/Win32 giống Modbus Poll.
4. **Giữ OLE/COM** để tương thích VBA/Python; bổ sung REST/CLI như tùy chọn.
5. **Bổ sung DBI extras** (device profile, write safety, diagnostics) ở chế độ tùy chọn và **companion Modbus Slave** ở P1.

Đặc tả triển khai chi tiết được trình bày trong [`dbi-modbus-poll-spec.md`](dbi-modbus-poll-spec.md).
