# Đặc tả chức năng — DBI Modbus Poll (parity 1:1 với Modbus Poll)

| Thuộc tính | Giá trị |
|---|---|
| Tên tài liệu | Đặc tả chức năng DBI Modbus Poll |
| Phiên bản | 0.3 (Draft — parity 1:1) |
| Ngày | 11/12/2026 |
| Trạng thái | Chờ review |
| Người soạn | Nhóm nghiên cứu DBI Modbus Poll |
| Đối tượng đọc | Product Owner, kiến trúc sư, dev, QA, kỹ sư ứng dụng DBI |
| Tài liệu liên quan | [`modbus-poll-parity-matrix.md`](modbus-poll-parity-matrix.md), [`modbus-poll-research.md`](modbus-poll-research.md), [`dbi-driver-integration.md`](dbi-driver-integration.md) |

> **Quy ước mức ưu tiên**
> - **[M] Must** — bắt buộc có trong bản parity 1.0.
> - **[S] Should** — nên có, dự kiến trong P1.
> - **[C] Could** — cân nhắc, P2 hoặc khi có nhu cầu.
>
> Các mục **[M]** là parity bắt buộc. Các mục **[S]/[C]** là DBI extras/companion, **không được thay đổi hành vi mặc định** của Modbus Poll.
>
> **Quy ước từ khóa:** “PHẢI” = yêu cầu bắt buộc; “NÊN” = khuyến nghị mạnh; “CÓ THỂ” = tùy chọn.

---

## Mục lục

1. [Mục tiêu và phạm vi](#1-mục-tiêu-và-phạm-vi)
2. [Kiến trúc tổng thể](#2-kiến-trúc-tổng-thể)
3. [Mô hình dữ liệu](#3-mô-hình-dữ-liệu)
4. [Yêu cầu chức năng chi tiết](#4-yêu-cầu-chức-năng-chi-tiết)
5. [UX/UI specification](#5-uxui-specification)
6. [Yêu cầu phi chức năng](#6-yêu-cầu-phi-chức-năng)
7. [Xử lý lỗi và khôi phục](#7-xử-lý-lỗi-và-khôi-phục)
8. [Tiêu chí nghiệm thu và kế hoạch kiểm thử](#8-tiêu-chí-nghiệm-thu-và-kế-hoạch-kiểm-thử)
9. [Roadmap triển khai](#9-roadmap-triển-khai)
10. [Rủi ro và câu hỏi mở](#10-rủi-ro-và-câu-hỏi-mở)
11. [Phụ lục](#11-phụ-lục)

---

## 1. Mục tiêu và phạm vi

### 1.1. Mục tiêu

Xây dựng **DBI Modbus Poll** — ứng dụng Modbus master/client desktop dành cho kỹ sư DBI — với mục tiêu **làm y chang Modbus Poll** (Witte Software 14.x), chỉ thay engine/nền tảng:

1. **Parity 1:1**: đầy đủ chức năng, workflow, menu, dialog, phím tắt và hành vi của Modbus Poll; không cắt bớt tính năng P0 trong [`modbus-poll-parity-matrix.md`](modbus-poll-parity-matrix.md).
2. **Chỉ Modbus**: Modbus RTU/ASCII/TCP/UDP/TLS; không tích hợp driver Delta/Omron/Mitsubishi/Siemens hay fieldbus khác.
3. **Windows desktop .NET 8**: WinForms (khuyến nghị để giống MDI/Win32) hoặc WPF.
4. **Dùng lại `DBI.Drivers.Modbus`** làm protocol core; mở rộng các khoảng trống P0 (timeout, raw PDU, FC mở rộng, validation, traffic hook, LRC).
5. **Có ghi trên thiết bị production**: cung cấp write safety/audit như tùy chọn bổ sung, nhưng mặc định vẫn giữ hành vi giống Modbus Poll.
6. **Có Modbus slave simulator**: companion app `DBI Modbus Slave`, dùng chung core, triển khai sau bản parity master.
7. **Tùy chọn DBI extras**: device profile, diagnostics, API/CLI, tiếng Việt — không thay đổi hành vi mặc định của Modbus Poll.

### 1.2. Đối tượng người dùng

| Persona | Nhu cầu chính | Tính năng trọng tâm |
|---|---|---|
| Kỹ sư phát triển thiết bị DBI | Kiểm thử protocol, frame thô, exception, timing | Test Center, traffic, scan, diagnostics, raw PDU |
| Kỹ sư dịch vụ/hiện trường | Đọc/ghi tham số, kiểm tra thiết bị nhanh | Device profile, write an toàn, kết nối nhanh, log |
| Kỹ sư tự động hóa/tích hợp | Thu thập dữ liệu, tự động hóa test | CLI, REST/WS API, CSV/XLSX, chart |
| QA/kiểm thử tuân thủ | Chạy bộ test lặp lại, so sánh kết quả | Test case, scan, export, diagnostics bundle |
| Quản trị/trưởng nhóm | Kiểm soát thao tác ghi, truy vết | Role, audit log, chính sách ghi |

### 1.3. Phạm vi

#### Trong phạm vi parity 1.0 (bắt buộc)

- **Chỉ Modbus**: Modbus **master/client**; không tích hợp driver Delta/Omron/Mitsubishi/Siemens hay fieldbus khác.
- **Windows desktop**: .NET 8; WinForms (khuyến nghị) hoặc WPF.
- **Dùng lại `DBI.Drivers.Modbus`** làm protocol core; bọc bằng `ModbusSession`/`LinkWorker`.
- **Kết nối**: Serial RTU, Serial ASCII, Modbus TCP, Modbus/TCP Security (TLS), Modbus UDP, RTU/ASCII over TCP/UDP; RTS/DSR/CTS/DTR/remove echo; custom baud; timeout/retry/reconnect.
- **Function code**: 01, 02, 03, 04, 05, 06, 08, 11, 15, 16, 17, 22, 23, 43/14.
- **Giao diện MDI**: nhiều cửa sổ dữ liệu, cascade/tile, new window (Ctrl+N).
- **Read/Write Definition** đầy đủ: slave ID, function, address, quantity, scan rate, read/write disabled, once (F6), disable on error, hide name columns, address in cell, PLC base 1, 6-digit, Enron/Daniel, rows.
- **Hiển thị**: alias/name, 28 format, format per cell, font, scaling, conditional colors, value names, copy/paste, print/preview.
- **Ghi**: write dialog, multiple write, broadcast, “Close dialog on Response OK”, dynamic write simulation.
- **Workspace**: `.dbipoll`/`.dbipollwin` tương đương `.mbw`/`.mbp`; export CSV; export `.mbs` (P1).
- **Logging**: text file và Excel; mọi tùy chọn giống MP (rate, on-change, errors, address, date/ms, delimiter, header, append, flush, midnight).
- **Chart**: 12 series, link cell, trục trái/phải, offset, stop/restart/continue/auto-pan, zoom/pan, export CSV/PNG.
- **Traffic**: Tx/Rx, stop/clear/save/copy/log/stop on error.
- **Test Center**: raw frame, comment, list, save/open, clear, add CRC/LRC, ASCII/TCP, copy.
- **Address Scan** (Alt+A) và **Slave Scan**, export.
- **OLE/COM Automation** tương đương `Application`/`Document`, read/write, properties, arrays, formats, colors, save.
- **Context help** F1/Shift+F1; print preview; broadcast; address base 0/1; 6-digit; performance mục tiêu.
- **Giao diện tiếng Việt/Anh** (không làm giảm parity).

#### Ngoài phạm vi parity 1.0

- **Modbus slave simulator**: companion app/module `DBI Modbus Slave`, P1.
- **DBI extras**: device profile/register map, write safety/audit nâng cao, diagnostics dashboard, API/CLI, historian, alarm — P1/P2, không thay đổi hành vi mặc định của MP.
- SCADA/HMI đầy đủ, điều khiển quy trình, logic PLC.
- Historian công nghiệp quy mô lớn, clustering, HA.
- Hỗ trợ fieldbus khác (PROFIBUS, BACnet, EtherCAT, OPC UA server…).
- Packet sniffer cấp hệ điều hành (chỉ bắt traffic của chính ứng dụng).
- Ứng dụng web/mobile.
- Linux/macOS (chỉ cân nhắc nếu DBI yêu cầu sau này).
- Đồng bộ đám mây, multi-tenant, SSO.

### 1.4. Giả định và quyết định đã chốt

1. **Chỉ Modbus**: app không tích hợp driver Delta/Omron/Mitsubishi/Siemens S7 hay fieldbus khác.
2. **Windows desktop**: .NET 8 + **WinForms** (khuyến nghị để giống MDI/Win32 của Modbus Poll); WPF là phương án thay thế.
3. **Làm y chang Modbus Poll**: mọi tính năng P0 trong parity matrix phải có; không cắt bớt.
4. **Dùng lại `DBI.Drivers.Modbus`** làm protocol core; app bọc thêm session/link worker và mở rộng driver khi cần.
5. **Có ghi trên thiết bị production**: write safety/audit là tùy chọn bổ sung; mặc định vẫn giữ hành vi giống Modbus Poll.
6. **Có Modbus slave simulator**: triển khai như companion app/module dùng chung protocol core, sau bản parity master.
6. DBI sở hữu hoặc cung cấp register map cho các dòng thiết bị/gateway cần hỗ trợ.
7. Thiết bị DBI tuân thủ Modbus RTU/TCP cơ bản; khác biệt vendor xử lý bằng profile (endianness, timing, exception đặc thù).
8. Ứng dụng chạy cục bộ trên máy kỹ sư, kết nối trực tiếp qua COM/USB-RS485 hoặc Ethernet.
9. Không có yêu cầu multi-user đồng thời trên cùng một workspace trong parity 1.0.
10. Ngôn ngữ mặc định là tiếng Việt; thuật ngữ kỹ thuật giữ tiếng Anh khi cần.
11. Sản phẩm là công cụ nội bộ hoặc thương mại của DBI; cơ chế license sẽ chốt sau.

### 1.5. Thuật ngữ

| Thuật ngữ | Giải thích |
|---|---|
| Master/Client | Thiết bị/ứng dụng khởi tạo request Modbus |
| Slave/Server | Thiết bị phản hồi request |
| ADU | Application Data Unit — khung đầy đủ trên đường truyền |
| PDU | Protocol Data Unit — phần function code + data |
| RTU | Modbus nhị phân trên serial, có CRC16 |
| ASCII | Modbus dạng ký tự ASCII, có LRC, khung `:`…CRLF |
| MBAP | Modbus Application Protocol header của Modbus TCP |
| Register | Thanh ghi 16-bit |
| Coil | Bit output có thể đọc/ghi (FC01/05/0F) |
| Discrete Input | Bit input chỉ đọc (FC02) |
| Holding Register | Thanh ghi đọc/ghi (FC03/06/10) |
| Input Register | Thanh ghi chỉ đọc (FC04) |
| Block | Một vùng dữ liệu được poll với slave ID + function + địa chỉ + số lượng |
| Tag/Cell | Một phần tử dữ liệu trong block, có metadata hiển thị |
| Scan rate | Chu kỳ poll của block (ms) |
| Word order | Thứ tự các thanh ghi 16-bit trong giá trị 32/64-bit |
| Byte order | Thứ tự byte trong mỗi thanh ghi |
| Quality | Trạng thái chất lượng giá trị: Good/Bad/Stale/Timeout/Exception |
| Device profile | Bộ mô tả thiết bị: register map, kiểu dữ liệu, đơn vị, quyền ghi… |
| Workspace | Tệp cấu hình tổng thể: kết nối, block, bố cục, chart, log… |
| Audit log | Nhật ký thao tác ghi/cấu hình phục vụ truy vết |

### 1.6. Nguyên tắc thiết kế

1. **An toàn ghi trước tiên.** Không có thao tác ghi nào diễn ra ngoài ý muốn; mọi ghi đều có xác nhận, kiểm tra và truy vết.
2. **Minh bạch giao thức.** Luôn hiển thị được cả giá trị đã giải mã và byte thô; lỗi phải nêu rõ nguyên nhân.
3. **Cấu hình là dữ liệu.** Workspace và profile là JSON có version, có thể diff, backup, chia sẻ.
4. **Parity cả automation.** OLE/COM là bắt buộc để tương thích VBA/Python như Modbus Poll; Excel logging không bắt buộc cài Excel (dùng OpenXML).
5. **Hiệu năng và ổn định.** Không chặn UI; chịu được chạy dài ngày; xử lý mất kết nối.
6. **Tách biệt theo liên kết vật lý.** Mỗi cổng serial/TCP là một “link” độc lập; không gửi chồng request trên cùng link.
7. **Tiếng Việt là công dân hạng nhất.** Toàn bộ UI, thông báo lỗi, tài liệu hướng dẫn có bản tiếng Việt.
8. **Có thể kiểm thử.** Mọi logic protocol/format/scheduler có unit test; có simulator để test tự động.

---

## 2. Kiến trúc tổng thể

### 2.1. Sơ đồ khối

```
┌────────────────────────────────────────────────────────────────────────┐
│                DBI Modbus Poll — WinForms .NET 8                       │
│                                                                        │
│  ┌──────────────────────────────────────────────────────────────────┐  │
│  │ MDI shell · menu · toolbar · status bar                          │  │
│  │ Data window · dialogs · chart · traffic · log                    │  │
│  └──────────────────────────────┬───────────────────────────────────┘  │
│                                 │ commands / events                    │
│  ┌──────────────────────────────▼───────────────────────────────────┐  │
│  │ DBI.ModbusPoll.Core (.NET 8 class library)                       │  │
│  │ Workspace · Profile · PollScheduler · LinkWorker · ModbusSession │  │
│  │ ValueCodec · WriteSafety · Log · Chart · Diagnostics · Scan       │  │
│  └───────┬───────────────────────┬───────────────────────┬──────────┘  │
│          │                       │                       │             │
│  ┌───────▼────────┐   ┌──────────▼─────────┐   ┌─────────▼─────────┐   │
│  │ DBI.Drivers.   │   │ Persistence        │   │ Local API / CLI   │   │
│  │ Modbus         │   │ SQLite + JSON      │   │ (P1)              │   │
│  │ TCP/RTU/ASCII  │   │                    │   │                   │   │
│  │ CRC16/MBAP/LRC │   │                    │   │                   │   │
│  └───────┬────────┘   └────────────────────┘   └───────────────────┘   │
│          │                                                             │
└──────────┼─────────────────────────────────────────────────────────────┘
           │
   ┌───────▼────────┐      ┌──────────────────┐
   │ COM / USB-RS485│      │ Ethernet         │
   │ RS-232/RS-485  │      │ TCP (UDP/TLS P1) │
   └───────┬────────┘      └────────┬─────────┘
           │                        │
      ┌────▼────────────────────────▼────┐
      │        Thiết bị DBI (slave)      │
      └──────────────────────────────────┘

┌────────────────────────────────────────────────────────────────────────┐
│  DBI Modbus Slave — companion WinForms app (P1)                        │
│  Dùng chung DBI.Drivers.Modbus (server API mở rộng) + data model       │
└────────────────────────────────────────────────────────────────────────┘
```

### 2.2. Thành phần và trách nhiệm

| Thành phần | Trách nhiệm chính |
|---|---|
| **WinForms MDI Shell** | Hiển thị menu, toolbar, status bar, cửa sổ dữ liệu con, dialog, thông báo; không xử lý protocol trực tiếp |
| **Workspace Service** | Tạo/mở/lưu workspace, autosave, migration, template |
| **Connection Manager** | Quản lý connection profile, vòng đời kết nối, trạng thái online/offline, reconnect |
| **ModbusSession** | Bọc `DBI.Drivers.Modbus` (`IUnifiedModbusMaster`), giữ cấu hình timeout, mở/đóng, gọi master |
| **LinkWorker** | Hàng đợi tuần tự cho mỗi link, ưu tiên write/read-once, inter-frame delay, retry/backoff |
| **DBI.Drivers.Modbus** | Protocol engine hiện có: TCP/RTU/ASCII, FC01–06/0F/10, CRC16, MBAP; mở rộng theo P0 |
| **Poll Scheduler** | Lên lịch poll theo block, ưu tiên, serialize theo link, backoff, jitter |
| **ValueCodec** | Ghép `ushort[]` thành 16/32/64-bit, áp dụng word/byte order, scaling, quality |
| **Write Service** | Kiểm tra quyền/giới hạn, xác nhận, gửi ghi, response; tùy chọn read-back/audit |
| **Profile Service** | Nạp/validate device profile, ánh xạ register map vào block/tag |
| **Log Service** | Ghi log CSV/TXT/JSONL/SQLite, rotation, flush, đóng gói |
| **Chart Service** | Cấp dữ liệu series, downsampling, cấu hình trục/màu, export |
| **Diagnostics** | Đếm Tx/Rx/lỗi, latency histogram, throughput, health score, diagnostic bundle |
| **Test Center** | Soạn frame thô, tính CRC/LRC, gửi/nhận, test case, assertion; cần raw PDU API |
| **Scan Service** | Quét slave ID, địa chỉ, nhận diện thiết bị (FC43/14), tiến trình/hủy |
| **Alarm Service** | Đánh giá rule, hysteresis, delay, sự kiện, thông báo |
| **Local API/CLI** | REST/WebSocket có token, CLI headless cho tự động hóa (P1) |
| **Persistence** | SQLite cho lịch sử/audit; JSON cho workspace/profile; OS keychain cho secrets |

### 2.3. Luồng đọc dữ liệu

1. Scheduler chọn block đến hạn theo scan rate và độ ưu tiên.
2. Nếu link đang bận, request vào hàng đợi của `LinkWorker`; không gửi chồng.
3. `ModbusSession` gọi master tương ứng trong `DBI.Drivers.Modbus` (TCP/RTU/ASCII).
4. Driver đóng gói/nhận frame; app kiểm tra bổ sung CRC/LRC, transaction ID, unit ID, function code, độ dài và byte count.
5. Nếu là exception response: map mã lỗi, đánh dấu quality `Exception`, cập nhật thống kê.
6. Nếu hợp lệ: `ValueCodec` giải mã register/coil, cập nhật snapshot của block, gắn timestamp và quality `Good`.
7. Phát sự kiện `data-updated` cho UI, log, chart, alarm, API.
8. UI coalesce cập nhật (mặc định 10 Hz) để không giảm FPS.

### 2.4. Luồng ghi dữ liệu

1. Người dùng chọn ô/nhóm ô và nhập giá trị mới.
2. Write Service kiểm tra: quyền ghi (nếu bật DBI mode), kiểu dữ liệu, min/max, enum, profile policy.
3. Hiển thị dialog xác nhận giống Modbus Poll: địa chỉ, giá trị cũ → mới, function code, slave ID; cảnh báo nếu là broadcast.
4. Tạm dừng block liên quan (hoặc đẩy request ghi lên ưu tiên cao nhất) để tránh ghi đè dữ liệu đang poll.
5. Gửi request ghi; chờ phản hồi; không tự động retry mù.
6. Nếu thành công và tùy chọn DBI read-back được bật, thực hiện read-back để xác nhận.
7. Nếu tùy chọn DBI audit được bật, ghi audit log (ai, khi nào, thiết bị, địa chỉ, giá trị cũ/mới, kết quả).
8. Tiếp tục poll block; cập nhật UI với response/giá trị đọc lại.

### 2.5. Quy tắc scheduler

- **Mỗi block có timer riêng**, không dùng một vòng lặp toàn cục duy nhất.
- **Mỗi link vật lý có một hàng đợi tuần tự**. Không bao giờ có hai transaction đồng thời trên cùng một cổng serial hoặc cùng một socket TCP.
- **Nhiều link chạy song song** (ví dụ COM3 và TCP 192.168.1.10 có thể poll đồng thời).
- **Ưu tiên:** write/read-once > block có scan rate nhỏ > block nền. Trong cùng mức ưu tiên, dùng FIFO có chống starvation.
- **Inter-frame delay:** sau mỗi phản hồi, chờ tối thiểu `delayBetweenPolls` (mặc định 20 ms serial, 1 ms TCP) trước request kế tiếp. Với RTU, đảm bảo khoảng im lặng ≥3.5 char time (hoặc 1.75 ms nếu baud >19200 theo chuẩn).
- **Backoff:** khi lỗi timeout/mất kết nối, tăng dần khoảng chờ (ví dụ 1s → 2s → 4s, tối đa 30s), reset khi thành công.
- **Jitter:** thêm độ lệch nhỏ (±5%) cho các block cùng chu kỳ để tránh dồn request.
- **Không chạy scan rate thấp hơn thời gian transaction tối thiểu**; hiển thị cảnh báo cấu hình.
- **Tạm dừng khi cửa sổ bị ẩn?** Không mặc định; cho phép tùy chọn “giảm tần suất khi không hiển thị”.

### 2.6. Công nghệ đề xuất

| Phương án | Stack | Ưu điểm | Nhược điểm | Khuyến nghị |
|---|---|---|---|---|
| **A** | .NET 8 + **WinForms** + `DBI.Drivers.Modbus` | MDI gốc giống Modbus Poll; DataGridView; menu/toolbar/status bar Win32; dễ đạt parity UI; tái dùng driver | UI cổ điển; cần style thủ công | **Khuyến nghị** |
| **B** | .NET 8 + WPF + `DBI.Drivers.Modbus` | UI hiện đại, MVVM, styling tốt | Phải giả lập MDI/docking; DataGrid cần cấu hình | Thay thế nếu ưu tiên UI |
| **C** | .NET 8 + WinUI 3 | Fluent, hiện đại | MDI/DataGrid phức tạp; packaging MSIX | Không ưu tiên |
| **D** | Tauri/Electron + Rust/Node | Cross-platform | Không tận dụng `DBI.Drivers.Modbus`; phải viết lại protocol | **Không khuyến nghị** |

**Quyết định:** **Phương án A — .NET 8 + WinForms + `DBI.Drivers.Modbus`.** Lý do:

- WinForms có **MDI gốc** (`IsMdiContainer`), menu/toolbar/status bar, `DataGridView` — gần với Modbus Poll nhất, giảm công giả lập.
- Tận dụng trực tiếp protocol engine và kiến thức sẵn có của DBI.
- Dễ đóng gói self-contained; không cần Node/Rust/WebView.
- Có thể tách `DBI.ModbusPoll.Core` thành thư viện dùng cho CLI/test.
- Companion slave app dùng chung core/data model, không phải viết lại.

**Lưu ý về driver:** `DBI.Drivers.Modbus` hiện sync và hard-code một số timeout. App PHẢI bọc trong `LinkWorker`/`Task.Run`, đồng thời mở rộng driver theo P0 (xem [`dbi-driver-integration.md`](dbi-driver-integration.md)). Không gọi master trực tiếp trên UI thread.

### 2.7. Lưu trữ

| Loại dữ liệu | Định dạng | Vị trí mặc định |
|---|---|---|
| Workspace | JSON có version (`.dbipoll`) | `%APPDATA%/DBI/ModbusPoll/workspaces/` |
| Device profile | JSON có version (`.dbiprofile`) | `%APPDATA%/DBI/ModbusPoll/profiles/` |
| App settings | JSON | `%APPDATA%/DBI/ModbusPoll/settings.json` |
| Log dữ liệu | CSV/TXT/JSONL | Thư mục người dùng chọn |
| Historian (P1) | SQLite | `%APPDATA%/DBI/ModbusPoll/history.db` |
| Audit log | SQLite + file JSONL | `%APPDATA%/DBI/ModbusPoll/audit/` |
| Traffic capture | File nhị phân/CSV | Thư mục người dùng chọn |
| Secrets (token, TLS key) | OS keychain | Windows Credential Manager |

- Workspace/profile PHẢI là **UTF-8**, có `schemaVersion`, có backup tự động trước khi migrate.
- Không lưu mật khẩu/token dạng plaintext trong workspace.
- Log/audit PHẢI có cơ chế rotation và giới hạn dung lượng.

### 2.8. Triển khai

- **Ứng dụng desktop WinForms .NET 8**, publish self-contained win-x64; cài đặt bằng Inno Setup (theo chuẩn DBI) hoặc MSI, ký số nếu phát hành ngoài nội bộ.
- **Auto-update:** kênh stable/beta, kiểm tra chữ ký gói cập nhật.
- **Portable mode:** tùy chọn chạy không cần cài đặt, lưu dữ liệu cạnh file thực thi.
- **CLI:** cùng bộ core, chạy headless trên Windows cho CI/test.
- **Companion Slave app:** cùng bộ cài hoặc installer riêng; dùng chung `DBI.ModbusPoll.Core` và `DBI.Drivers.Modbus`.

---

## 3. Mô hình dữ liệu

### 3.1. Thực thể chính

| Thực thể | Mô tả | Khóa |
|---|---|---|
| `Workspace` | Tệp cấu hình tổng thể, chứa danh sách connection, block, chart, layout | `id`, `schemaVersion` |
| `ConnectionProfile` | Cấu hình một kết nối (serial/TCP/UDP/TLS) | `id` |
| `PollBlock` | Một vùng dữ liệu được poll | `id`, tham chiếu `connectionId` |
| `Cell` | Một phần tử trong block (register/coil) với metadata hiển thị | `offset` trong block, `key` toàn cục |
| `DeviceProfile` | Mô tả thiết bị/register map | `profileId`, `version` |
| `RegisterDef` | Định nghĩa một register trong profile | `key` |
| `LogSession` | Một phiên ghi log | `id` |
| `ChartConfig` | Cấu hình biểu đồ và series | `id` |
| `AlarmRule` | Quy tắc cảnh báo | `id` |
| `AuditEvent` | Sự kiện ghi/cấu hình | `id`, `timestamp` |
| `AppSettings` | Tùy chọn ứng dụng | — |

### 3.2. Ví dụ Workspace JSON

```json
{
  "schemaVersion": 1,
  "id": "ws-01HZX3",
  "name": "Tram bom so 1",
  "createdAt": "2026-12-11T08:00:00+07:00",
  "updatedAt": "2026-12-11T09:30:00+07:00",
  "connections": [
    {
      "id": "conn-1",
      "name": "USB-RS485 COM3",
      "type": "serial",
      "mode": "rtu",
      "port": "COM3",
      "baudRate": 19200,
      "dataBits": 8,
      "parity": "even",
      "stopBits": 1,
      "responseTimeoutMs": 1000,
      "delayBetweenPollsMs": 20,
      "retries": 0,
      "rtsToggle": false
    },
    {
      "id": "conn-2",
      "name": "Gateway 192.168.1.10",
      "type": "tcp",
      "host": "192.168.1.10",
      "port": 502,
      "connectTimeoutMs": 1000,
      "responseTimeoutMs": 1000,
      "keepAlive": true
    }
  ],
  "blocks": [
    {
      "id": "blk-1",
      "connectionId": "conn-1",
      "name": "Thong so van hanh",
      "slaveId": 1,
      "function": 3,
      "startAddress": 0,
      "quantity": 10,
      "scanRateMs": 1000,
      "addressBase": 0,
      "enabled": true,
      "disableOnError": false,
      "cells": [
        {
          "offset": 0,
          "key": "temperature",
          "name": "Nhiet do",
          "format": "float32",
          "wordOrder": "CDAB",
          "unit": "°C",
          "scale": { "enabled": false },
          "access": "R"
        },
        {
          "offset": 2,
          "key": "setpoint",
          "name": "Setpoint",
          "format": "float32",
          "wordOrder": "CDAB",
          "unit": "°C",
          "access": "RW",
          "min": -40,
          "max": 125
        }
      ]
    }
  ],
  "charts": [],
  "layout": { "activeBlockId": "blk-1", "bottomPanel": "traffic" }
}
```

### 3.3. Ví dụ Device Profile JSON

```json
{
  "schemaVersion": 1,
  "profileId": "dbi.example.transducer",
  "version": "1.0.0",
  "name": "DBI Example Transducer",
  "vendor": "DBI",
  "description": "Profile mau cho thiet bi DBI; thay bang register map thuc te.",
  "match": {
    "deviceIdCode": "DBI-EXAMPLE",
    "vendorName": "DBI"
  },
  "defaults": {
    "wordOrder": "CDAB",
    "byteOrder": "big",
    "scanRateMs": 1000
  },
  "registers": [
    {
      "key": "temperature",
      "name": "Nhiet do",
      "function": 3,
      "address": 0,
      "type": "float32",
      "unit": "°C",
      "access": "R",
      "precision": 2,
      "min": -40,
      "max": 125
    },
    {
      "key": "setpoint",
      "name": "Setpoint",
      "function": 3,
      "address": 2,
      "type": "float32",
      "unit": "°C",
      "access": "RW",
      "precision": 2,
      "min": -40,
      "max": 125
    },
    {
      "key": "status",
      "name": "Trang thai",
      "function": 3,
      "address": 4,
      "type": "uint16",
      "access": "R",
      "enum": {
        "0": "Idle",
        "1": "Running",
        "2": "Fault"
      }
    }
  ]
}
```

Schema đầy đủ sẽ được đặc tả trong một tài liệu riêng khi triển khai. Các trường tối thiểu:

- `profileId`, `version`, `name`, `vendor`.
- `match` (nếu có): `deviceIdCode`, `vendorName`, `productCode`.
- `defaults`: word order, byte order, scan rate, timeout.
- `registers[]`: `key`, `name`, `function`, `address`, `type`, `unit`, `access`, `precision`, `min`, `max`, `enum`, `bits`, `critical`, `description`.
- `types` hỗ trợ: `int16`, `uint16`, `int32`, `uint32`, `int64`, `uint64`, `float32`, `float64`, `bit`, `bitset`.
- `access`: `R`, `W`, `RW`.
- `critical`: tag nguy hiểm, cần xác nhận đặc biệt trước khi ghi.
- `bits`: ánh xạ bit → nhãn cho kiểu `bitset`.

### 3.4. Quy tắc địa chỉ

Ứng dụng lưu **địa chỉ protocol base 0** làm nguồn sự thật. Hiển thị có thể chuyển đổi:

| Chế độ hiển thị | Công thức | Ví dụ protocol 0 |
|---|---|---|
| Protocol (base 0) | `addr` | `0` |
| PLC (base 1) | `addr + 1` | `1` |
| Coils (0x) | `addr + 1` (5 chữ số) | `00001` |
| Discrete Inputs (1x) | `addr + 10001` | `10001` |
| Input Registers (3x) | `addr + 30001` | `30001` |
| Holding Registers (4x) | `addr + 40001` | `40001` |
| Holding 6 chữ số | `addr + 400001` | `400001` |

- UI PHẢI hiển thị **cả địa chỉ protocol và địa chỉ PLC/4x** (có thể chọn cột hiển thị).
- Khi người dùng nhập địa chỉ PLC/4x, ứng dụng tự quy đổi và hiển thị preview trước khi lưu.
- Cảnh báo nếu địa chỉ + quantity vượt 65535.
- Cảnh báo nếu block đọc/ghi vượt giới hạn function code.
- Cho phép chọn base mặc định trong Settings; mặc định là base 0 để tương thích Modbus Poll.

### 3.5. Biểu diễn giá trị và quality

Mỗi giá trị trong block gồm:

| Trường | Mô tả |
|---|---|
| `raw` | Mảng 16-bit register hoặc bit thô |
| `value` | Giá trị đã giải mã (number/bigint/string) |
| `display` | Chuỗi hiển thị theo format/scaling/unit |
| `quality` | `Good`, `Bad`, `Stale`, `Timeout`, `Exception`, `Uncertain` |
| `timestamp` | Thời điểm nhận phản hồi (ISO-8601, có ms) |
| `exceptionCode` | Nếu quality = `Exception` |
| `latencyMs` | Thời gian từ request đến response |

- Giá trị 64-bit PHẢI được xử lý chính xác bằng `long`/`ulong` native .NET; không dùng `double` cho integer 64-bit.
- `NaN`/`Infinity` của float PHẢI hiển thị rõ, không crash.
- Khi mất kết nối, giá trị cũ chuyển `Stale` (không xóa trắng) và hiển thị tuổi dữ liệu.
- Khi timeout, quality `Timeout`; khi exception, `Exception` kèm mã.

### 3.6. Versioning và migration

- Mọi file JSON PHẢI có `schemaVersion`.
- Khi mở file phiên bản cũ, ứng dụng tự migrate; trước khi migrate PHẢI tạo backup `.bak`.
- Nếu không migrate được, hiển thị lỗi rõ ràng và không ghi đè file gốc.
- Profile có `version` riêng (semver); workspace tham chiếu profile theo `profileId` + `version`.
- Cho phép “upgrade profile” và hiển thị diff các register thay đổi.

---

## 4. Yêu cầu chức năng chi tiết

> Mỗi yêu cầu có mã `FR-<MODULE>-<số>`, mức ưu tiên và tiêu chí chấp nhận (AC). Các tiêu chí này được dùng trực tiếp để viết test case.

### 4.1. Quản lý workspace và phiên làm việc

**FR-WS-01 [M] — Tạo, mở, lưu workspace**
- Tạo workspace mới với tên, mô tả, danh sách connection/block.
- Mở workspace từ file `.dbipoll`, gần đây (recent files), hoặc template.
- Lưu, lưu thành, lưu tất cả; cảnh báo nếu có thay đổi chưa lưu khi đóng.
- **AC:** Mở lại workspace khôi phục đúng connection, block, format, scaling, màu, chart, bố cục và log settings; dữ liệu hiển thị không bị mất cấu hình.

**FR-WS-02 [M] — Autosave và phục hồi sau sự cố**
- Tự động lưu bản nháp mỗi 60 giây (cấu hình được) và khi thay đổi quan trọng.
- Khi khởi động lại sau crash, đề nghị phục hồi bản nháp.
- **AC:** Tắt ứng dụng đột ngột, mở lại, có thể phục hồi workspace gần nhất với mất mát tối đa 60 giây thay đổi.

**FR-WS-03 [S] — Template và workspace mẫu**
- Cung cấp template: “Serial RTU cơ bản”, “Modbus TCP cơ bản”, “DBI device profile”, “Test nhanh 10 holding registers”.
- Cho phép lưu workspace hiện tại thành template.
- **AC:** Tạo workspace mới từ template trong ≤3 thao tác, có dữ liệu mẫu hiển thị ngay khi kết nối.

**FR-WS-04 [S] — Import/export cấu hình**
- Xuất/nhập connection profile, block definition, device profile dưới dạng JSON.
- Hỗ trợ import register map CSV theo template.
- **AC:** Xuất rồi nhập lại cho cấu hình tương đương; báo lỗi rõ nếu schema không hợp lệ.

**FR-WS-05 [M] — MDI đa cửa sổ giống Modbus Poll**
- Cửa sổ chính là MDI container; mỗi block là một cửa sổ con (data window) có title, minimize/maximize/close trong parent.
- Hỗ trợ cascade/tile, sắp xếp cửa sổ, lưu vị trí/kích thước vào workspace.
- `Ctrl+N` mở cửa sổ mới; menu File → New; toolbar New.
- **AC:** Mở 10 data window, cascade/tile, lưu workspace, mở lại khôi phục đúng vị trí/kích thước/trạng thái.

**FR-WS-06 [C] — Chế độ portable và đồng bộ**
- Chạy portable, lưu dữ liệu cạnh executable.
- Đồng bộ workspace qua thư mục mạng/cloud (không bắt buộc trong parity 1.0).

**FR-WS-07 [M] — Export CSV và Modbus Slave (.mbs)**
- Export names/values theo comma, semicolon hoặc tab; chọn thư mục/file.
- Export names, values, formatting sang định dạng `.mbs` để mở bằng companion Slave app.
- **AC:** File CSV mở đúng bằng Excel/LibreOffice; file `.mbs` import được vào DBI Modbus Slave với đúng tên/giá trị/format.

**FR-WS-08 [S] — Import workspace Modbus Poll (.mbw/.mbp)**
- Đọc file `.mbw`/`.mbp` của Modbus Poll và chuyển sang định dạng DBI (best-effort).
- Cảnh báo các thuộc tính không hỗ trợ; không ghi đè file gốc.
- **AC:** Import workspace mẫu có 3 cửa sổ, giữ đúng slave ID/function/address/quantity/format cơ bản.

### 4.2. Kết nối và transport

**FR-CONN-01 [M] — Serial RTU/ASCII**
- Hỗ trợ cổng COM, RTU và ASCII.
- Tham số: baud rate (300–921600, custom), data bits 7/8, parity None/Odd/Even, stop bits 1/2.
- Hiển thị danh sách cổng khả dụng, làm mới khi cắm/rút USB.
- **AC:** Kết nối thiết bị/simulator RTU 19200-8E1, đọc 10 register thành công; cấu hình sai parity trả timeout/lỗi rõ ràng.

**FR-CONN-02 [M] — Modbus TCP client**
- Kết nối tới host/IP + port (mặc định 502), IPv4/IPv6, hostname.
- Cấu hình connect timeout, response timeout, keep-alive.
- **AC:** Kết nối simulator TCP, đọc/ghi thành công; rút mạng, ứng dụng phát hiện và tự reconnect theo chính sách.

**FR-CONN-03 [M] — Modbus UDP**
- Gửi/nhận datagram tới host/port; xử lý mất gói/timeout.
- **AC:** Đọc thành công qua UDP; mất gói được đánh dấu timeout, không treo UI.

**FR-CONN-04 [M] — RTU/ASCII over TCP/UDP**
- Đóng gói khung RTU/ASCII trong TCP/UDP, không dùng MBAP.
- **AC:** Kết nối thiết bị/gateway yêu cầu chế độ này, đọc đúng dữ liệu.

**FR-CONN-05 [M] — Modbus/TCP Security (TLS)**
- TLS 1.2/1.3, port mặc định 802; cấu hình certificate/CA, client certificate nếu cần.
- Không cho phép TLS không xác thực chứng chỉ trừ khi người dùng bật rõ ràng “allow insecure” kèm cảnh báo.
- **AC:** Kết nối tới server TLS hợp lệ; certificate sai bị từ chối với thông báo rõ.

**FR-CONN-06 [M] — Timeout, retry, reconnect**
- Response timeout mặc định 1000 ms (50–100000 ms).
- Retry cho **đọc** 0–3 lần (mặc định 0 hoặc 1); **không tự retry ghi**.
- Reconnect tự động khi mất kết nối, backoff 1s→2s→4s… tối đa 30s; có nút reconnect thủ công.
- **AC:** Rút kết nối trong lúc poll, ứng dụng chuyển Offline, thử lại, tự Online khi có kết nối; không crash, không mất cấu hình.

**FR-CONN-07 [M] — Trạng thái kết nối**
- Hiển thị `Disconnected`, `Connecting`, `Connected`, `Reconnecting`, `Error` kèm thời gian, lỗi gần nhất.
- Mỗi connection có đèn trạng thái và thống kê nhanh.
- **AC:** Trạng thái cập nhật trong ≤500 ms khi thay đổi; lỗi gần nhất xem được chi tiết.

**FR-CONN-08 [M] — Nhiều kết nối đồng thời**
- Cho phép nhiều connection serial/TCP cùng lúc; mỗi connection quản lý danh sách block riêng.
- **AC:** Poll đồng thời COM3 và TCP; dữ liệu hai link độc lập, không chặn nhau.

**FR-CONN-09 [M] — Tùy chọn serial nâng cao**
- RTS toggle (pre/post delay), DTR, flow control DSR/CTS, remove echo.
- Cảnh báo khi dùng RTS toggle trên Windows vì độ chính xác timing.
- **AC:** Hoạt động với bộ chuyển RS-232/RS-485 không tự đổi hướng; cấu hình lưu/khôi phục đúng.

**FR-CONN-10 [M] — Phát hiện cổng và mạng**
- Liệt kê cổng COM kèm mô tả thiết bị (nếu OS cung cấp).
- Hỗ trợ nhập hostname/IP; phân giải DNS; hiển thị IP đã kết nối.
- **AC:** Cắm USB-RS485 mới, cổng xuất hiện trong danh sách mà không cần khởi động lại app.

**FR-CONN-11 [C] — Kiểm tra mạng**
- Nút ping/TCP connect test tới host:port; hiển thị thời gian phản hồi.
- **AC:** Báo thành công/thất bại trong ≤5 giây.

**FR-CONN-12 [S] — Thư viện connection profile**
- Lưu connection thành profile có tên, tái sử dụng giữa các workspace.
- Nhân bản, export/import, đặt mặc định.
- **AC:** Tạo 5 profile, chuyển workspace vẫn dùng lại được.

### 4.3. Định nghĩa đọc/ghi (block)

**FR-RW-01 [M] — Tạo block**
- Nhập: tên, connection, slave ID (0–255), function code, địa chỉ bắt đầu, quantity, scan rate.
- Chọn function đọc: 01, 02, 03, 04.
- Chọn function ghi tương ứng khi thao tác: 05/06/0F/10.
- **AC:** Tạo block 10 holding register, poll 1000 ms, dữ liệu cập nhật đúng.

**FR-RW-02 [M] — Validate giới hạn**
- Chặn quantity vượt giới hạn chuẩn (2000 coil/input; 125 register đọc; 1968 coil ghi; 123 register ghi).
- Chặn địa chỉ + quantity > 65535.
- Cảnh báo scan rate nhỏ hơn thời gian transaction ước tính.
- **AC:** Nhập quantity 126 cho FC03 bị chặn kèm thông báo; không gửi request sai.

**FR-RW-03 [M] — Chế độ địa chỉ**
- Hỗ trợ protocol base 0, PLC base 1, ký hiệu 0x/1x/3x/4x, 6 chữ số.
- Hiển thị preview quy đổi ngay khi nhập.
- **AC:** Nhập `40011` tự quy đổi thành protocol `10`; lưu và đọc đúng địa chỉ 10.

**FR-RW-04 [M] — Điều khiển poll**
- Scan rate 0–3.600.000 ms; 0 = không tự động poll.
- Bật/tắt poll từng block; “Read once”/“Write once”.
- “Disable on error” tùy chọn.
- **AC:** Tắt poll, giá trị giữ nguyên và có nhãn Disabled; Read once vẫn hoạt động.

**FR-RW-05 [M] — Tùy chọn hiển thị block**
- Số dòng hiển thị, ẩn/hiện cột tên, hiện địa chỉ trong ô, chọn cột địa chỉ PLC.
- **AC:** Thay đổi tùy chọn áp dụng ngay, lưu vào workspace.

**FR-RW-06 [M] — Nhiều cửa sổ dữ liệu và broadcast**
- Mỗi data window tương ứng một block (slave ID + function + address + quantity); mở nhiều cửa sổ cho nhiều slave/vùng dữ liệu.
- Hỗ trợ slave ID 0 (broadcast) cho ghi, kèm cảnh báo không có phản hồi.
- **AC:** Mở 3 cửa sổ cho 3 slave khác nhau, poll độc lập; ghi broadcast không chờ response và UI cảnh báo.

**FR-RW-07 [M] — Function code đầy đủ**
- Hỗ trợ FC08 Diagnostics, FC11 (0x0B) Get Comm Event Counter, FC17 (0x11) Report Server ID, FC22 (0x16) Mask Write Register, FC23 (0x17) Read/Write Multiple Registers, FC43/14 (0x2B/0x0E) Read Device Identification.
- Mỗi FC có dialog nhập tham số và hiển thị kết quả/exception giống Modbus Poll.
- **AC:** Mỗi FC gửi/nhận đúng với simulator; exception hiển thị đúng mã.

**FR-RW-08 [M] — Chế độ đặc biệt của Modbus Poll**
- Enron/Daniel mode: 4x5001–5999 là 32-bit integer, 4x7001–7999 là 32-bit float.
- Hỗ trợ địa chỉ 6 chữ số (400101 → 100), PLC base 1, address in cell.
- Custom raw PDU qua Test Center.
- **AC:** Cấu hình Enron trả 32-bit đúng theo vendor extension; địa chỉ 6 chữ số quy đổi đúng.

**FR-RW-11 [M] — Rows, hide name columns, address in cell**
- Cho phép chọn số dòng hiển thị; ẩn/hiện cột tên; hiện địa chỉ trong ô giá trị (`2000 = 00000`).
- **AC:** Thay đổi áp dụng ngay và lưu vào workspace.

**FR-RW-12 [M] — Read/Write Disabled và Disable on error**
- “Read/Write Disabled” tạm dừng poll nhưng vẫn cho Read/Write once (F6).
- “Disable on error” tự dừng khi lỗi.
- **AC:** Bật disabled, không có request tự động; F6 vẫn gửi; disable-on-error dừng sau lỗi cấu hình.

**FR-RW-09 [M] — Đọc một lần và làm mới**
- Nút/Shortcut “Read once” gửi request ngay lập tức, không đợi scan rate.
- **AC:** Nhấn F6, dữ liệu cập nhật trong vòng một chu kỳ transaction.

**FR-RW-10 [S] — Nhân bản block**
- Clone block, đổi slave ID/địa chỉ nhanh; áp dụng cho nhiều thiết bị cùng profile.
- **AC:** Clone 10 thiết bị từ một block mẫu trong ≤2 phút.

### 4.4. Hiển thị dữ liệu

**FR-GRID-01 [M] — Định dạng 16/32/64-bit**
- Hỗ trợ tối thiểu 28 format: 16-bit signed/unsigned/hex/binary/ASCII-hex; 32/64-bit signed/unsigned; float32/float64; mỗi loại 32/64-bit có 4 thứ tự word/byte.
- Gán format cho từng ô hoặc cả cột.
- **AC:** Giá trị mẫu (ví dụ `07 5B CD 15` = 123456789) hiển thị đúng ở cả 4 word order; test tự động so khớp golden vector.

**FR-GRID-02 [M] — Word/byte order**
- Cấu hình AB CD, CD AB, BA DC, DC BA (Big/Little, byte swap) cho giá trị nhiều register.
- Khi ghi giá trị 32/64-bit, dùng đúng thứ tự đã chọn.
- **AC:** Đọc/ghi round-trip với thiết bị/simulator ở cả 4 thứ tự.

**FR-GRID-03 [M] — Tên, alias, mô tả**
- Mỗi ô có tên hiển thị, alias, mô tả, đơn vị.
- Hỗ trợ copy/paste nhiều dòng từ Excel/CSV.
- **AC:** Dán 100 tên từ clipboard, hiển thị đúng thứ tự, lưu vào workspace.

**FR-GRID-04 [M] — Scaling và precision**
- Scaling tuyến tính 2 điểm (X1,Y1)-(X2,Y2), precision 0–10.
- Chỉ áp dụng cho integer 16/32-bit; tự tắt với float/64-bit.
- Hiển thị cả giá trị raw và giá trị scaled (tùy chọn).
- **AC:** Raw 0–1000 map thành 0–100.0 với 1 chữ số thập phân; công thức khớp test.

**FR-GRID-05 [M] — Value names/enum**
- Ánh xạ giá trị số sang nhãn văn bản (file hoặc profile enum).
- Nếu không có nhãn, hiển thị số.
- **AC:** Giá trị 0/1/2 hiển thị Idle/Running/Fault theo enum profile.

**FR-GRID-06 [M] — Conditional colors**
- 3 bộ màu: normal, rule 1, rule 2; 7 toán tử (bằng, >, <, ≥, ≤, AND bitwise cho 16-bit).
- Áp dụng cho từng ô/nhóm; tùy chọn áp dụng cả cột tên.
- **AC:** Giá trị >0 nền xanh, <0 nền đỏ; rule 1 ưu tiên rule 2.

**FR-GRID-07 [M] — Quality, timestamp, raw**
- Hiển thị quality, timestamp, latency, raw hex (có thể bật/tắt cột).
- Khi lỗi, ô hiển thị trạng thái thay vì giá trị cũ gây hiểu nhầm.
- **AC:** Timeout hiển thị `Timeout` + thời điểm; exception hiển thị mã và mô tả.

**FR-GRID-08 [M] — Tìm kiếm, lọc, copy/paste**
- Tìm theo tên/địa chỉ/giá trị; lọc theo quality, khoảng giá trị, trạng thái.
- Copy/paste vùng chọn ra clipboard (tab-separated) và từ clipboard vào.
- **AC:** Lọc 10.000 dòng còn các dòng lỗi trong ≤200 ms; copy dán đúng định dạng.

**FR-GRID-09 [M] — Font, cột, in ấn**
- Chọn font/size/màu; ẩn/hiện/sắp xếp/resize/freeze cột.
- Print preview và in danh sách giá trị hiện tại kèm header (workspace, thời gian, connection).
- **AC:** In ra đúng cột đã chọn; preview khớp bản in.

**FR-GRID-10 [M] — Hiệu năng bảng lớn**
- Hiển thị ≥10.000 ô với virtualization; không giật khi cập nhật 10 Hz.
- **AC:** 10.000 ô cập nhật 10 Hz, CPU UI <30%, thao tác cuộn mượt.

**FR-GRID-11 [M] — Locale**
- Hỗ trợ dấu thập phân `,` hoặc `.` theo locale; định dạng ngày giờ theo timezone.
- **AC:** Chuyển locale, giá trị hiển thị và nhập liệu đúng; không lỗi parse.

**FR-GRID-12 [C] — Bitfield viewer**
- Xem một register 16/32-bit dưới dạng 16/32 bit riêng lẻ, đặt tên từng bit, bật/tắt bit.
- **AC:** Bật bit 3 tạo giá trị 0x0008 và ghi đúng xuống thiết bị.

### 4.5. Ghi dữ liệu và an toàn

**FR-WR-01 [M] — Ghi một hoặc nhiều giá trị (giống Modbus Poll)**
- Double-click ô hoặc nhập số để mở dialog ghi.
- Ghi một register/coil; ghi nhiều ô đã chọn (FC10/0F).
- Tùy chọn “Close dialog on Response OK”.
- Dialog hiển thị giá trị hiện tại/mới, function ghi, response/exception.
- **AC:** Ghi setpoint float32 nhận response OK; ghi 10 register cùng lúc thành công; dialog tự đóng khi bật tùy chọn.

**FR-WR-02 [M] — Chọn function ghi và validate**
- Tự chọn FC phù hợp (05/06/0F/10); cho phép override có cảnh báo.
- Validate kiểu dữ liệu/độ dài/địa chỉ; min/max/enum chỉ áp dụng khi bật DBI profile policy.
- **AC:** Nhập chữ vào ô số bị chặn; ở chế độ mặc định giống MP, giá trị ngoài dải vẫn ghi được; khi bật policy, giá trị ngoài min/max bị chặn.

**FR-WR-03 [S] — DBI write-enable (tùy chọn, không phá parity)**
- Mặc định giống Modbus Poll: mở dialog ghi và gửi khi người dùng xác nhận.
- Tùy chọn DBI: bật “Cho phép ghi” theo connection/thiết bị; khi tắt, mọi nút ghi bị vô hiệu.
- Tùy chọn xác nhận hai bước cho tag critical/broadcast.
- **AC:** Ở chế độ mặc định, hành vi ghi giống MP; khi bật write-enable, thao tác ghi bị chặn nếu chưa mở khóa.

**FR-WR-04 [S] — Read-back verification**
- Sau khi ghi, mặc định đọc lại vùng vừa ghi trong ≤1 chu kỳ và so sánh.
- Nếu block không poll (scan rate 0) hoặc đang tạm dừng, thực hiện một lần đọc ngay sau khi ghi.
- Nếu lệch, hiển thị cảnh báo “ghi không được xác nhận” và đánh dấu tag.
- **AC:** Thiết bị giả lập bỏ qua ghi, ứng dụng phát hiện sai lệch và cảnh báo.

**FR-WR-05 [S] — Audit log**
- Ghi lại: thời gian, user (nếu có), workspace, connection, slave ID, function, địa chỉ, tag, giá trị cũ/mới, kết quả, latency, exception.
- Audit log không được sửa/xóa bởi người dùng thường; có export.
- **AC:** Mỗi thao tác ghi tạo đúng một bản ghi; truy vấn theo thời gian/thiết bị/tag.

**FR-WR-06 [S] — Dry-run/simulation**
- Cho phép mô phỏng ghi: hiển thị frame sẽ gửi, không thực sự gửi.
- **AC:** Dry-run tạo frame đúng như ghi thật nhưng không thay đổi thiết bị.

**FR-WR-07 [S] — Policy theo profile**
- Profile có thể đánh dấu tag: read-only, cần xác nhận, min/max, enum, “critical”.
- Tag critical không cho ghi nếu chưa bật chế độ “advanced write”.
- **AC:** Ghi tag read-only bị chặn; tag critical yêu cầu xác nhận đặc biệt.

**FR-WR-08 [M] — Ưu tiên và không retry mù**
- Ghi được ưu tiên hơn poll; tạm dừng block liên quan trong lúc ghi.
- Không tự động gửi lại lệnh ghi khi timeout (tránh ghi trùng).
- **AC:** Timeout ghi hiển thị “không rõ kết quả”, hướng dẫn đọc lại; không tự gửi lại.

**FR-WR-09 [M] — Cảnh báo broadcast**
- Khi slave ID = 0, hiển thị cảnh báo đỏ, không chờ phản hồi, ghi audit với kết quả “unknown”.
- **AC:** Ghi broadcast không treo chờ timeout; UI cảnh báo rõ.

**FR-WR-10 [M] — Dynamic write simulation (Modbus Poll v14)**
- Tự động thay đổi giá trị theo kịch bản (ramp, random, sin) để test thiết bị.
- Cấu hình khoảng giá trị, bước, chu kỳ, tag/ô áp dụng; bật/tắt.
- **AC:** Bật simulation, giá trị thay đổi theo cấu hình và ghi theo chu kỳ; tắt thì dừng ngay.

**FR-WR-11 [M] — Broadcast write**
- Cho phép chọn slave ID 0; hiển thị cảnh báo; không chờ response.
- **AC:** Ghi broadcast không treo timeout; UI hiển thị kết quả “không xác nhận”.

### 4.6. Device profile và register map DBI

**FR-PROF-01 [S] — Schema profile**
- Định nghĩa JSON schema cho device profile (xem 3.3), có validate và version.
- Hỗ trợ mô tả: thiết bị, register, kiểu dữ liệu, đơn vị, quyền, scaling, enum, bitfield, min/max, mô tả, nhóm chức năng.
- **AC:** Profile hợp lệ được nạp; profile sai schema bị từ chối kèm lỗi tại dòng/cột.

**FR-PROF-02 [S] — Thư viện profile**
- Danh sách profile theo dòng thiết bị/phiên bản; tìm kiếm, import/export, nhân bản.
- Kèm profile mẫu của DBI (điền register map thật khi có).
- **AC:** Chọn profile, tạo block tự động với đầy đủ tên/đơn vị/format.

**FR-PROF-03 [S] — Áp dụng metadata tự động**
- Khi tạo block từ profile, tự điền địa chỉ, quantity, format, word order, unit, scaling, quyền ghi.
- Khi profile cập nhật, hiển thị diff và cho phép áp dụng.
- **AC:** Block tạo từ profile có tên/đơn vị đúng, không cần nhập thủ công.

**FR-PROF-04 [S] — Nhận diện thiết bị**
- Dùng FC43/14 Read Device Identification để đọc VendorName, ProductCode, MajorMinorRevision, VendorUrl, ProductName, ModelName.
- So khớp với profile; nếu không khớp, cảnh báo và cho chọn profile thủ công.
- **AC:** Kết nối thiết bị, app hiển thị đúng model/firmware và đề xuất profile tương ứng.

**FR-PROF-05 [S] — Validate và lint profile**
- Kiểm tra trùng key, chồng lấn địa chỉ, kiểu dữ liệu không hợp lệ, vượt giới hạn function.
- **AC:** Profile có hai register cùng địa chỉ bị cảnh báo; vẫn cho lưu nếu người dùng xác nhận.

**FR-PROF-06 [S] — Profile mẫu và tài liệu**
- Cung cấp ít nhất một profile mẫu + CSV template + hướng dẫn tạo profile.
- **AC:** Kỹ sư có thể tạo profile mới từ CSV trong ≤15 phút.

**FR-PROF-07 [C] — Dò register map**
- Quét các dải địa chỉ, thử function code, phát hiện vùng hợp lệ và gợi ý profile.
- **AC:** Với simulator, phát hiện đúng vùng register đã định nghĩa; không gây timeout quá lâu.

### 4.7. Poll scheduler và hiệu năng

**FR-POLL-01 [M] — Timer độc lập cho từng block**
- Mỗi block có scan rate riêng, chạy độc lập; block scan 100 ms không bị block 10 s làm chậm.
- **AC:** Đo thực tế: block 100 ms đạt ≥90% số chu kỳ trong 60 giây khi link đủ nhanh.

**FR-POLL-02 [M] — Tuần tự hóa theo link**
- Không gửi chồng request trên cùng cổng serial/socket.
- Đảm bảo inter-frame delay và khoảng im lặng RTU.
- **AC:** Traffic monitor không có hai request chồng lên nhau; khoảng cách frame ≥ cấu hình.

**FR-POLL-03 [M] — Song song giữa các link**
- Các connection khác nhau poll đồng thời.
- **AC:** COM3 100 ms và TCP 100 ms cùng đạt ≥90% chu kỳ.

**FR-POLL-04 [M] — Ưu tiên**
- Write/read-once được ưu tiên; block tần suất cao trước block tần suất thấp; chống starvation.
- **AC:** Trong lúc poll nền, ghi có phản hồi trong ≤2 lần transaction.

**FR-POLL-05 [S] — Backoff và jitter**
- Backoff khi lỗi; jitter nhỏ cho block cùng chu kỳ.
- **AC:** Khi thiết bị offline, số request/giây giảm dần theo cấu hình; không spam.

**FR-POLL-06 [M] — Pause/resume/stop**
- Tạm dừng toàn bộ, tạm dừng connection, tạm dừng block; resume không mất cấu hình.
- **AC:** Pause dừng request ngay; resume tiếp tục đúng scan rate.

**FR-POLL-07 [C] — Adaptive polling**
- Tự tăng/giảm scan rate theo tải hoặc theo thay đổi dữ liệu.
- **AC:** Cấu hình bật/tắt; hành vi được ghi log.

**FR-POLL-08 [M] — Thống kê timing**
- Đo latency từng request, số request thành công/lỗi, chu kỳ thực tế so với cấu hình.
- **AC:** Dashboard hiển thị p50/p95/p99 latency và cycles/s.

### 4.8. Ghi log và xuất dữ liệu

**FR-LOG-01 [M] — Log text/CSV**
- Ghi ra TXT/CSV với delimiter cấu hình (comma, semicolon, tab, fixed-width).
- Mỗi block hoặc mỗi workspace một file; đặt tên theo template (ngày giờ, workspace, block).
- **AC:** File mở được bằng Excel; số dòng khớp số chu kỳ log.

**FR-LOG-02 [M] — Tần suất log**
- “Mỗi lần đọc” hoặc theo chu kỳ giây độc lập với scan rate.
- Tùy chọn “chỉ ghi khi thay đổi”.
- **AC:** Chế độ on-change không tạo dòng trùng khi dữ liệu không đổi.

**FR-LOG-03 [M] — Nội dung log**
- Timestamp ISO-8601 (tùy chọn ms), tên tag, địa chỉ, giá trị raw, giá trị scaled, đơn vị, quality, exception, latency.
- Header: workspace, connection, slave ID, function, profile, phiên bản app.
- **AC:** File log có header đầy đủ; lỗi timeout/exception được ghi rõ.

**FR-LOG-04 [M] — Vòng đời file**
- Append hoặc tạo mới; flush ngay (tùy chọn); rotation theo dung lượng/ngày; tạo file mới lúc nửa đêm.
- **AC:** Chạy qua nửa đêm tạo file mới đúng; crash không mất các dòng đã flush.

**FR-LOG-05 [S] — JSONL/SQLite**
- Ghi JSONL cho tích hợp; ghi SQLite làm historian nhẹ để truy vấn.
- **AC:** Truy vấn SQLite theo tag/khoảng thời gian trả kết quả đúng.

**FR-LOG-06 [M] — Xuất XLSX**
- Xuất dữ liệu hiện tại/lịch sử ra `.xlsx` có header, định dạng số, nhiều sheet.
- **AC:** File mở được bằng Excel/LibreOffice, dữ liệu khớp bảng.

**FR-LOG-07 [S] — Trình xem lịch sử**
- Xem, lọc, tìm kiếm dữ liệu đã log; vẽ nhanh chart từ lịch sử.
- **AC:** Lọc 1 triệu dòng theo thời gian/tag trong ≤2 giây.

**FR-LOG-08 [M] — Điều khiển log**
- Start/stop/status theo block/workspace; hiển thị đường dẫn file, số dòng, dung lượng, lỗi ghi.
- Tùy chọn “Start log when OK is pressed” và “Start log when workspace is opened”.
- **AC:** Dừng log, file đóng an toàn; mở lại không hỏng dữ liệu; tự start theo cấu hình.

**FR-LOG-09 [M] — Excel logging trực tiếp (giống Modbus Poll)**
- Ghi trực tiếp dữ liệu vào file Excel; mỗi data window một sheet.
- Tùy chọn header 1–3 dòng (tên log, poll definition, tên cột), log rate, on-change, stop after N dòng.
- Dùng OpenXML/ClosedXML để không bắt buộc cài Excel; nếu Excel được cài, có thể mở file để xem.
- **AC:** Log 1.000 dòng vào `.xlsx`, mở bằng Excel/LibreOffice, đúng sheet/header/giá trị.

### 4.9. Biểu đồ thời gian thực

**FR-CHART-01 [M] — Chart realtime**
- Tối đa 12 series/chart; nhiều chart; gán series từ ô dữ liệu hoặc tag profile.
- **AC:** 12 series cập nhật 10 Hz, chart vẫn mượt.

**FR-CHART-02 [M] — Cấu hình series**
- Màu, tên, trục Y trái/phải, offset, visibility, độ dày, kiểu đường.
- **AC:** Thay đổi cấu hình áp dụng ngay và lưu vào workspace.

**FR-CHART-03 [M] — Chế độ trục X**
- Stop at end, Restart at end, Continue, Auto Panning; giới hạn số điểm.
- **AC:** Mỗi chế độ hoạt động đúng khi đạt giới hạn điểm.

**FR-CHART-04 [M] — Tương tác**
- Zoom kéo chuột trái, pan chuột phải, reset zoom, pause/resume, tooltip giá trị.
- **AC:** Thao tác zoom/pan không làm mất dữ liệu; reset về đúng.

**FR-CHART-05 [M] — Export**
- Xuất CSV series, PNG chart; copy dữ liệu vào clipboard.
- **AC:** CSV mở được bằng Excel; PNG đúng kích thước/tỷ lệ.

**FR-CHART-06 [S] — Giữ dữ liệu và downsampling**
- Giới hạn điểm trong RAM; downsampling (LTTB) khi vượt ngưỡng; lưu lịch sử nếu bật historian.
- **AC:** 1 triệu điểm không làm treo UI; chart vẫn phản ánh xu hướng.

**FR-CHART-07 [C] — Nhiều chart và ngưỡng**
- Nhiều chart trong workspace; vẽ đường ngưỡng alarm; đồng bộ trục thời gian.
- **AC:** Ngưỡng hiển thị đúng; chart đồng bộ khi pan/zoom.

### 4.10. Traffic monitor

**FR-TRAF-01 [M] — Bắt và giải mã traffic**
- Ghi lại mọi frame Tx/Rx của ứng dụng: timestamp, direction, connection, slave ID, function, địa chỉ, số byte, hex, decode, latency, lỗi.
- Phân biệt request/response/exception.
- **AC:** Mỗi transaction xuất hiện đúng hai dòng (Tx/Rx) hoặc một dòng lỗi; decode khớp frame.

**FR-TRAF-02 [M] — Điều khiển**
- Pause/resume, clear, save, copy, auto-scroll.
- **AC:** Pause giữ nguyên nội dung; save/copy đúng định dạng.

**FR-TRAF-03 [S] — Bộ lọc và ring buffer**
- Lọc theo connection, slave, function, lỗi, khoảng thời gian; tìm hex/text.
- Giới hạn bộ nhớ (ví dụ 100.000 frame) theo kiểu ring buffer.
- **AC:** Lọc 100.000 frame trong ≤300 ms; bộ nhớ không tăng vô hạn.

**FR-TRAF-04 [M] — Log traffic**
- Ghi traffic ra file; tùy chọn stop on error; đóng gói kèm diagnostics.
- **AC:** File traffic mở được, có timestamp và đủ trường.

**FR-TRAF-05 [S] — Xuất raw**
- Xuất frame thô dạng hex/binary để phân tích bằng công cụ khác.
- **AC:** File xuất tái tạo đúng byte sequence.

### 4.11. Test Center (raw frame)

**FR-TEST-01 [M] — Soạn và gửi frame thô**
- Nhập chuỗi hex, có comment `//`; gửi qua connection đang chọn.
- Hiển thị Tx/Rx hex, độ dài, thời gian, lỗi.
- **AC:** Gửi frame đọc 10 holding register TCP đến simulator, nhận đúng response.

**FR-TEST-02 [M] — Tính checksum và đóng gói**
- Tự tính CRC16 (RTU) hoặc LRC (ASCII); thêm CRLF cho ASCII.
- Tự đóng gói MBAP cho TCP (transaction ID, protocol ID, length, unit ID).
- **AC:** Frame tạo ra khớp golden frame của chuẩn.

**FR-TEST-03 [M] — Bộ test case**
- Lưu/xóa/nhân bản test case; import/export file; nhóm theo mục đích.
- **AC:** Lưu 50 test case, mở lại đúng thứ tự/nội dung.

**FR-TEST-04 [S] — Assertion và chạy lặp**
- Kỳ vọng response (hex pattern/độ dài/exception); chạy N lần hoặc trong T giây; thống kê pass/fail/latency.
- **AC:** Chạy 1000 lần, báo đúng số pass/fail, không rò rỉ bộ nhớ.

**FR-TEST-05 [M] — Cảnh báo an toàn**
- Cảnh báo khi gửi frame thô có thể ghi/thay đổi thiết bị; yêu cầu xác nhận.
- **AC:** Frame có FC ghi yêu cầu xác nhận trước khi gửi.

**FR-TEST-06 [C] — Kịch bản test**
- Chuỗi bước (gửi, chờ, assert, delay) có thể lưu/chạy lại; xuất báo cáo.
- **AC:** Chạy kịch bản 10 bước, báo cáo đúng từng bước.

### 4.12. Quét thiết bị và địa chỉ

**FR-SCAN-01 [M] — Slave scan**
- Quét dải slave ID 1–247 (cấu hình), gửi request đọc tối thiểu, ghi nhận ID phản hồi.
- Hiển thị ID, latency, function/exception, số lần thành công.
- **AC:** Phát hiện đúng các slave giả lập trong dải; không treo khi có ID không tồn tại.

**FR-SCAN-02 [M] — Address scan**
- Quét dải địa chỉ theo function chọn trước; hiển thị địa chỉ hợp lệ/không hợp lệ/exception.
- Cho phép bước quét, giới hạn số lượng, tạm dừng/hủy.
- **AC:** Quét 1000 địa chỉ, hủy giữa chừng trong ≤1 giây, kết quả đã quét được giữ.

**FR-SCAN-03 [M] — Device identification scan**
- Quét FC43/14 để lấy thông tin nhận diện thiết bị.
- **AC:** Hiển thị vendor/product/revision đúng với simulator/thiết bị.

**FR-SCAN-04 [M] — Tiến trình, hủy, throttle**
- Hiển thị tiến trình, thời gian ước tính, tốc độ; cho phép hủy; cấu hình delay giữa request.
- **AC:** Hủy scan dừng gửi request ngay; kết quả một phần được giữ.

**FR-SCAN-05 [M] — Xuất kết quả**
- Xuất CSV/JSON; copy clipboard.
- **AC:** File xuất có đầy đủ cột và mở được bằng Excel.

**FR-SCAN-06 [C] — Dò register map và baud**
- Dò vùng register theo function; thử baud/parity để tìm cấu hình serial đúng.
- **AC:** Tự tìm đúng baud/parity của simulator trong danh sách cho phép.

### 4.13. Chẩn đoán và thống kê

**FR-DIAG-01 [M] — Bộ đếm**
- Tx, Rx, timeout, CRC/LRC error, exception, response time, reconnect, bytes.
- Theo connection, block, slave, function.
- **AC:** Bộ đếm khớp traffic monitor sau 1000 transaction.

**FR-DIAG-02 [M] — Phân loại lỗi**
- Phân loại: timeout, connection lost, CRC, invalid length, invalid function, exception (mã 01–0B), invalid transaction ID.
- Hiển thị mô tả tiếng Việt + mã.
- **AC:** Mỗi loại lỗi có thể tái hiện bằng simulator và được phân loại đúng.

**FR-DIAG-03 [S] — Latency/throughput**
- p50/p95/p99, min/max/avg, request/s, bytes/s, cycles/s.
- **AC:** Dashboard cập nhật ≤1 giây; số liệu khớp log.

**FR-DIAG-04 [S] — Health score**
- Điểm sức khỏe connection dựa trên tỷ lệ lỗi, latency, timeout, exception.
- **AC:** Khi rút cáp, health chuyển Bad trong ≤5 giây.

**FR-DIAG-05 [S] — Function chẩn đoán**
- FC08 Diagnostics (echo, counters), FC11 Get Comm Event Counter, FC17 Report Server ID.
- **AC:** Gửi và hiển thị kết quả đúng; exception hiển thị rõ.

**FR-DIAG-06 [S] — Diagnostic bundle**
- Đóng gói: settings (không chứa secret), workspace, profile, log gần đây, traffic, thống kê, phiên bản app/OS.
- **AC:** Tạo file zip trong ≤10 giây; có thể gửi cho đội hỗ trợ.

**FR-DIAG-07 [C] — Self-test**
- Kiểm tra serial loopback/TCP loopback, đo latency, phát hiện driver lỗi.
- **AC:** Báo pass/fail từng hạng mục.

### 4.14. Cảnh báo và sự kiện

**FR-ALM-01 [S] — Rule cảnh báo**
- Điều kiện: tag, toán tử, ngưỡng, thời gian duy trì, hysteresis, mức độ (Info/Warning/Critical).
- **AC:** Rule “>80 trong 5 giây” chỉ kích hoạt khi vượt ngưỡng đủ thời gian.

**FR-ALM-02 [S] — Chống rung (hysteresis/delay)**
- Cấu hình deadband và delay on/off.
- **AC:** Giá trị dao động quanh ngưỡng không tạo hàng loạt sự kiện.

**FR-ALM-03 [S] — Thông báo và nhật ký**
- Hiển thị toast/panel, âm thanh tùy chọn, event log, đánh dấu đã đọc/ack.
- **AC:** Sự kiện xuất hiện trong ≤1 giây; ack lưu trạng thái.

**FR-ALM-04 [C] — Webhook/email**
- Gửi thông báo ra webhook/email khi alarm; retry và log.
- **AC:** Webhook nhận đúng payload; lỗi mạng được retry theo chính sách.

**FR-ALM-05 [C] — Lịch sử alarm**
- Truy vấn, lọc, export lịch sử alarm.
- **AC:** Lọc theo thời gian/mức độ/tag trả đúng.

### 4.15. Tự động hóa: OLE/COM (parity) và CLI/API (DBI)

**FR-AUTO-07 [M] — OLE/COM Automation server (giống Modbus Poll)**
- Đăng ký COM server với các object `Application` và `Document`; hỗ trợ `CreateObject` từ VBA/Python.
- `Application`: Connection, IPAddress, ServerPort, ConnectTimeout, ResponseTimeout, DelayBetweenPolls, SerialPort, BaudRate, DataBits, Parity, StopBits, Mode, IPVersion, OpenConnection, CloseConnection, ShowCommunicationTraffic, CloseCommunicationTraffic.
- `Document`: ReadCoils, ReadDiscreteInputs, ReadHoldingRegisters, ReadInputRegisters, WriteSingleCoil, WriteSingleRegister, WriteMultipleCoils, WriteMultipleRegisters, ShowWindow, Rows, EnableRefresh, ResizeAllColumns, ResizeWindow, Save, ReadResult.
- **AC:** Chạy được ví dụ VBA/Python tương đương Modbus Poll: mở connection, đọc 10 register, lấy mảng giá trị.

**FR-AUTO-08 [M] — OLE data properties và formats**
- Cung cấp `SRegisters`, `URegisters`, `Floats`, `Doubles`, `Ints_32`, `UInts_32`, `Ints_64`, `UInts_64`, `Coils`.
- `ByteOrder`, `SetFormat`, `GetFormat`, `FormatAll`, `SetName`, `GetName`.
- Conditional colors: `ColorsSetColors`, `ColorsSetRules`, `ColorsClear`, `ColorsUpdateCell`.
- **AC:** Set format/byte order/name qua COM, đọc lại đúng như UI; ví dụ Python chạy thành công.

**FR-AUTO-09 [S] — ProgID tương thích**
- Cung cấp ProgID `DBIModbusPoll.Application`/`DBIModbusPoll.Document`.
- Tùy chọn alias `Mbpoll.Application`/`Mbpoll.Document` nếu không xung đột với Modbus Poll đã cài; cảnh báo khi đăng ký.
- **AC:** VBA dùng ProgID DBI hoạt động; alias (nếu bật) hoạt động trên máy chưa cài Modbus Poll.

**FR-AUTO-01 [S] — CLI headless**
- Lệnh: `connect`, `read`, `write`, `scan`, `log`, `run-test`, `version`.
- Hỗ trợ JSON output; exit code theo kết quả.
- **AC:** Chạy `dbi-poll read --host 127.0.0.1 --slave 1 --fc 3 --addr 0 --qty 10` trả JSON đúng.

**FR-AUTO-02 [S] — REST/WebSocket cục bộ**
- REST cho cấu hình/đọc/ghi; WebSocket cho stream dữ liệu/sự kiện.
- Endpoint tối thiểu: `/health`, `/connections`, `/blocks`, `/values`, `/write`, `/logs`, `/events`.
- **AC:** OpenAPI mô tả đầy đủ; đọc/ghi qua API khớp UI.

**FR-AUTO-03 [S] — Bảo mật API**
- Chỉ bind loopback mặc định; token bắt buộc; CORS hạn chế; rate limit.
- **AC:** Không có token bị 401; token sai bị từ chối; không lộ secret trong log.

**FR-AUTO-04 [S] — Tài liệu và ví dụ**
- Ví dụ Python/JavaScript/PowerShell; Postman collection; hướng dẫn CI.
- **AC:** Chạy được ví dụ trên máy sạch với simulator.

**FR-AUTO-05 [S] — Tích hợp Excel/CSV**
- Xuất/nhập CSV; xuất XLSX; không phụ thuộc cài đặt Excel.
- **AC:** File xuất mở được bằng Excel/LibreOffice.

**FR-AUTO-06 [C] — Bridge MQTT/OPC UA**
- Xuất dữ liệu tag lên MQTT/OPC UA theo cấu hình.
- **AC:** Client bên ngoài nhận đúng giá trị/timestamp/quality.

### 4.16. UI, ngôn ngữ và tùy chọn

**FR-UI-01 [M] — Bố cục chính giống Modbus Poll**
- MDI parent với menu, toolbar, status bar; các data window con chứa DataGridView.
- Menu: File, Connection, Setup, Display, Function, Tools, Help.
- Panel phụ: Communication Traffic, Log, Error/Status (có thể mở/đóng).
- **AC:** Bố cục/menu/toolbar/status bar tương đương Modbus Poll; data window MDI hoạt động đúng.

**FR-UI-02 [M] — Menu và phím tắt**
- Menu đầy đủ như parity matrix (File/Connection/Setup/Display/Function/Help).
- Phím tắt giống Modbus Poll: F3, F8, F6, Ctrl+N, Alt+A, Alt+T, Alt+L, Alt+O, Alt+R, Alt+Shift+C, Ctrl+Shift+S, Ctrl+Shift+V, F1/Shift+F1.
- **AC:** Bảng phím tắt đầy đủ trong Help; thao tác đúng; không xung đột.

**FR-UI-03 [M] — Tiếng Việt/tiếng Anh**
- Chuyển ngôn ngữ không cần khởi động lại; lưu lựa chọn.
- Thông báo lỗi có bản dịch; thuật ngữ kỹ thuật có thể giữ tiếng Anh trong ngoặc.
- **AC:** Chuyển ngôn ngữ, toàn bộ UI chính đổi ngôn ngữ; không có chuỗi hard-code.

**FR-UI-04 [M] — Settings**
- Ngôn ngữ, theme, font, address base mặc định, timeout mặc định, thư mục log, auto-update, telemetry (mặc định tắt).
- **AC:** Settings lưu và áp dụng cho workspace mới.

**FR-UI-05 [S] — Onboarding và demo (DBI extra)**
- Lần chạy đầu giới thiệu 3 bước: tạo kết nối, tạo block, đọc dữ liệu.
- Workspace demo với simulator (nếu có) hoặc dữ liệu mẫu.
- **AC:** Người dùng mới đọc được dữ liệu trong ≤5 phút; có thể bỏ qua.

**FR-UI-06 [S] — Theme và accessibility**
- Light/dark/system; high contrast; cỡ chữ; điều hướng bàn phím; nhãn cho screen reader.
- **AC:** Kiểm tra keyboard-only cho các luồng chính; màu sắc đạt tương phản tối thiểu.

**FR-UI-07 [M] — Trợ giúp theo ngữ cảnh**
- F1 mở help đúng màn hình; Shift+F1 bật help mode (con trỏ có dấu ?) để click vào control.
- Link tới tài liệu protocol/profile.
- **AC:** F1 trên dialog Connection mở đúng mục; Shift+F1 click toolbar mở đúng help của nút.

**FR-UI-08 [S] — Thông báo**
- Toast, banner, trung tâm thông báo; không chặn UI với lỗi không nghiêm trọng.
- **AC:** Lỗi timeout hiển thị không modal; lỗi cấu hình nghiêm trọng có hướng dẫn sửa.

**FR-UI-09 [M] — Status line và hiển thị exception**
- Status bar hiển thị trạng thái kết nối, Tx/Error counters, exception/error gần nhất, “Disabled”, latency.
- Exception hiển thị mã + mô tả giống Modbus Poll.
- **AC:** Gây exception 02 trên simulator, status line hiển thị đúng; bộ đếm Tx/Error cập nhật.

**FR-UI-10 [M] — Cửa sổ Communication/Log/Error**
- Mở/đóng từ menu Display/Setup; có thể để mở trong lúc thao tác cửa sổ khác.
- **AC:** Mở traffic/log/error, thao tác data window không bị chặn.

### 4.17. Hệ thống, cài đặt và cập nhật

**FR-SYS-01 [M] — Cài đặt và ký số**
- Publish self-contained `win-x64`; installer Inno Setup (theo chuẩn DBI) hoặc MSI; gỡ cài đặt sạch; giữ cấu hình người dùng khi nâng cấp.
- Ký số executable/installer nếu phát hành ngoài nội bộ.
- **AC:** Cài trên máy sạch (không cần .NET runtime), chạy được; nâng cấp giữ workspace/settings.

**FR-SYS-02 [S] — Auto-update**
- Kiểm tra phiên bản, tải và cài bản cập nhật có chữ ký; kênh stable/beta.
- **AC:** Cập nhật từ bản cũ thành công, không mất dữ liệu; chữ ký sai bị từ chối.

**FR-SYS-03 [S] — Crash report**
- Thu thập crash dump/log tối thiểu, hỏi người dùng trước khi gửi; mặc định không gửi.
- **AC:** Crash tạo file cục bộ; không tự động gửi khi chưa đồng ý.

**FR-SYS-04 [C] — License/activation**
- Cơ chế license nếu sản phẩm thương mại; offline activation; quản lý thiết bị.
- **AC:** License hợp lệ mở đầy đủ tính năng; hết hạn chuyển chế độ read-only/demo.

**FR-SYS-05 [M] — Log ứng dụng**
- Log nội bộ có mức độ (error/warn/info/debug), rotation, không chứa secret.
- **AC:** Có thể bật debug để điều tra; file log không vượt giới hạn cấu hình.

**FR-SYS-06 [S] — Backup/restore**
- Sao lưu/khôi phục settings, workspace, profile; export toàn bộ cấu hình.
- **AC:** Backup rồi restore trên máy khác cho cấu hình tương đương.

### 4.18. Companion app — DBI Modbus Slave (P1)

> Là ứng dụng/module riêng, dùng chung `DBI.ModbusPoll.Core` và `DBI.Drivers.Modbus`; không trộn vào màn hình master.

**FR-SLAVE-01 [S] — Server TCP/RTU/ASCII**
- Chạy Modbus slave/server trên TCP port (mặc định 502), serial RTU/ASCII; cấu hình unit ID.
- **AC:** Master (DBI Modbus Poll) đọc/ghi được dữ liệu giả lập qua TCP và RTU.

**FR-SLAVE-02 [S] — Data window/register map**
- Nhiều cửa sổ slave; mỗi cửa sổ định nghĩa coils, discrete inputs, holding/input registers; alias, format, giá trị mặc định.
- **AC:** Tạo 2 slave ID với register map khác nhau, master đọc đúng từng slave.

**FR-SLAVE-03 [S] — Ghi/giả lập giá trị**
- Cho phép sửa giá trị trực tiếp; giá trị thay đổi theo script/ramp/random/sin; giữ giá trị khi master ghi.
- **AC:** Master ghi vào holding register, slave hiển thị giá trị mới; giá trị giả lập cập nhật theo cấu hình.

**FR-SLAVE-04 [S] — Exception/latency simulation**
- Giả lập exception 01–0B, timeout, mất kết nối, delay phản hồi theo rule.
- **AC:** Bật exception 02, master nhận đúng mã; bật delay 500 ms, master thấy latency tăng.

**FR-SLAVE-05 [S] — Import/export**
- Import register map từ CSV/JSON/profile; export cấu hình; mở file `.mbs` do master xuất.
- **AC:** Import profile DBI, master đọc đúng địa chỉ/giá trị.

**FR-SLAVE-06 [S] — Traffic/log**
- Hiển thị request/response, log ra file, thống kê.
- **AC:** Traffic khớp với master; log đầy đủ timestamp/PDU.

---

## 5. UX/UI specification

### 5.1. Bố cục chính (MDI giống Modbus Poll)

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  DBI Modbus Poll — [Workspace: Tram bom 1]                                  │
│  File   Connection   Setup   Display   Function   Help                      │
├──────────────────────────────────────────────────────────────────────────────┤
│  [Connect] [Disconnect] [New] [Read/Write Definition] [Read Once] [Log] ...  │
├──────────────────────────────────────────────────────────────────────────────┤
│  ┌─ Slave 1 — 03 Read Holding Registers — Address 0, Qty 10 — 1000 ms ────┐  │
│  │ Name          Address   Value       Unit   Address-in-cell             │  │
│  │ Nhiet do      40001     25.4        °C     40001 = 0000                │  │
│  │ Setpoint      40003     30.0        °C     40003 = 0002                │  │
│  │ Trang thai    40005     Running           40005 = 0004                │  │
│  └─────────────────────────────────────────────────────────────────────────┘  │
│  ┌─ Slave 2 — 04 Read Input Registers — Address 100, Qty 5 — 500 ms ─────┐  │
│  │ ...                                                                     │  │
│  └─────────────────────────────────────────────────────────────────────────┘  │
├──────────────────────────────────────────────────────────────────────────────┤
│ Connected · Tx: 1234 · Error: 0 · 12 ms · 1.0 Hz · Last: OK                 │
└──────────────────────────────────────────────────────────────────────────────┘
```

Có thể mở thêm cửa sổ **Communication**, **Log**, **Error/Status** từ menu; các cửa sổ này không chặn data window.

### 5.2. Thành phần

| Vùng | Nội dung | Hành vi |
|---|---|---|
| Menu bar | File, Connection, Setup, Display, Function, Help | Đầy đủ như parity matrix; phím tắt |
| Toolbar | Connect/Disconnect, New, Read/Write Definition, Read Once, Log, Chart, Scan | Nút bật/tắt theo ngữ cảnh |
| MDI client | Các data window con | Cascade/tile/minimize/maximize; lưu vị trí |
| Data window | Grid: Name, Address, Value, Unit, Address-in-cell, Quality (tùy chọn) | Sort/resize/freeze; format per cell |
| Communication window | Tx/Rx, hex, decode, timestamp, lỗi | Stop/Clear/Save/Copy/Log/Stop on Error |
| Log window | Trạng thái log, file, số dòng | Start/Stop |
| Status bar | Connected/Disabled, Tx/Error, latency, scan rate, last error | Cập nhật realtime |

### 5.3. Luồng chính

**Luồng 1 — Kết nối và đọc dữ liệu lần đầu**

1. Mở app → onboarding hoặc workspace trống.
2. Nhấn **Kết nối** (F3) → chọn Serial/TCP → nhập tham số → **Kết nối**.
3. Nhấn **Block mới** (F8) → chọn connection, slave ID, function, địa chỉ, quantity, scan rate.
4. Nhấn **OK** → block xuất hiện, dữ liệu bắt đầu cập nhật.
5. Nếu lỗi: banner giải thích (timeout, exception, sai parity…), gợi ý kiểm tra.

**Luồng 2 — Ghi an toàn**

1. (Tùy chọn DBI) Bật **Cho phép ghi** cho connection/thiết bị; mặc định giống Modbus Poll.
2. Double-click ô → dialog ghi hiển thị giá trị cũ/mới.
3. Nhập giá trị → **Write** → xác nhận.
4. App gửi lệnh, chờ response, hiển thị kết quả/exception; read-back là tùy chọn DBI.
5. Nếu exception/lệch (khi bật read-back): cảnh báo, tag chuyển quality tương ứng, audit ghi nhận (nếu bật).

**Luồng 3 — Ghi log và xem biểu đồ**

1. Chọn block → **Log** → chọn file, tần suất, nội dung → **Bắt đầu**.
2. Chọn ô → **Link to Chart** → chọn series.
3. Mở **Chart** → xem realtime, zoom/pan.
4. **Stop log**, **Export CSV/PNG**.

**Luồng 4 — Chẩn đoán sự cố**

1. Mở **Traffic** → xem frame gần nhất, lỗi.
2. Mở **Errors/Statistics** → xem loại lỗi, latency, tỷ lệ thành công.
3. Dùng **Test Center** gửi frame thô để cô lập vấn đề.
4. Xuất **Diagnostic bundle** gửi đội hỗ trợ.

### 5.4. Dialog chính

| Dialog | Trường bắt buộc | Hành vi |
|---|---|---|
| Connection Setup | Loại, cổng/IP, port, baud, parity, timeout | Validate realtime; test kết nối; lưu profile |
| Read/Write Definition | Connection, slave ID, function, address, quantity, scan rate | Preview địa chỉ quy đổi; cảnh báo giới hạn; chọn base |
| Write Value | Giá trị mới, function | Hiển thị cũ→mới, xác nhận, response/exception; read-back tùy chọn |
| Scaling | X1,Y1,X2,Y2, precision | Preview kết quả; chỉ bật với integer |
| Conditional Colors | Rule 1/2, toán tử, giá trị, màu | Preview trên ô mẫu |
| Value Names | Cặp giá trị → nhãn | Import/export text; áp dụng |
| Log Setup | File, tần suất, delimiter, header, rotation | Ước tính dung lượng; start/stop |
| Chart Setup | Series, trục, màu, giới hạn điểm | Preview; lưu workspace |
| Test Center | Chuỗi hex, connection, checksum | Gửi; hiển thị Tx/Rx; lưu case |
| Scan | Dải ID/địa chỉ, function, delay | Tiến trình, hủy, export |
| Settings | Ngôn ngữ, theme, base, timeout, thư mục | Áp dụng ngay/lưu |

### 5.5. Phím tắt đề xuất

| Phím | Chức năng |
|---|---|
| `F3` | Connection Setup |
| `F8` | Read/Write Definition |
| `F6` | Read/Write once |
| `Ctrl+N` | Data window mới |
| `Ctrl+O` / `Ctrl+S` | Mở / lưu workspace |
| `Ctrl+Alt+S` | Save As (tránh xung đột với Scaling) |
| `Alt+A` | Address Scan |
| `Alt+T` | Test Center |
| `Alt+L` | Log Setup |
| `Alt+O` | Stop logging |
| `Alt+R` | Real-time Chart |
| `Alt+Shift+C` | Conditional Colors |
| `Ctrl+Shift+S` | Scaling (giống Modbus Poll) |
| `Ctrl+Shift+V` | Value Names |
| `Esc` | Hủy dialog/scan |
| `Ctrl+C` / `Ctrl+V` | Copy/paste vùng chọn |
| `F1` / `Shift+F1` | Trợ giúp / context help |

> Phím tắt có thể tùy biến trong Settings; xung đột được cảnh báo.

### 5.6. Trạng thái và thông điệp

| Trạng thái | Hiển thị | Hành động |
|---|---|---|
| Chưa kết nối | Banner xám “Chưa kết nối — nhấn F3” | Mở Connection Setup |
| Đang kết nối | Spinner + “Đang kết nối…” | Hủy |
| Đã kết nối | Chấm xanh + latency | Ngắt |
| Mất kết nối | Banner đỏ + lỗi gần nhất | Reconnect / mở traffic |
| Timeout | Ô `Timeout` + banner nhẹ | Kiểm tra cáp/địa chỉ/timeout |
| Exception | Ô `Exception 02` + mô tả | Xem help mã lỗi |
| Write bị chặn | Toast vàng + lý do | Bật write-enable/kiểm tra quyền |
| Ghi không xác nhận | Cảnh báo đỏ trên tag | Đọc lại/kiểm tra thiết bị |
| Scan đang chạy | Progress + hủy | Hủy |
| Log đang ghi | Icon đỏ + số dòng | Stop |

### 5.7. Nguyên tắc UX

- **Không giấu thông tin quan trọng:** luôn thấy trạng thái kết nối, chất lượng dữ liệu, write-enable.
- **Không phá hủy ngầm:** thao tác ghi/xóa/scan đều có xác nhận hoặc hủy được.
- **Phản hồi tức thì:** thao tác UI phản hồi <100 ms; tác vụ dài có tiến trình.
- **Nhất quán:** cùng một khái niệm (block, tag, quality) dùng cùng thuật ngữ ở mọi nơi.
- **Tối ưu bàn phím:** kỹ sư có thể thao tác nhanh không cần chuột.
- **Tiếng Việt tự nhiên:** tránh dịch máy; giữ thuật ngữ Modbus chuẩn.

### 5.8. Chế độ tương thích Modbus Poll

Để đảm bảo “y chang”, app có **chế độ mặc định giống Modbus Poll**:

- Address base 0; PLC base 1 là tùy chọn.
- Write dialog mở khi double-click/gõ số; gửi khi xác nhận; không bắt buộc write-enable/read-back.
- Menu/toolbar/dialog/phím tắt/terms giống MP.
- Log text mặc định; Excel log là tùy chọn.
- Không tự bật device profile/diagnostics dashboard/API.

**DBI mode** (tùy chọn) bổ sung: device profile, write safety/audit/read-back, diagnostics, tiếng Việt, CLI/API — không thay đổi hành vi mặc định ở trên.

---

## 6. Yêu cầu phi chức năng

### 6.1. Hiệu năng

| Mã | Yêu cầu | Mục tiêu |
|---|---|---|
| NFR-PERF-01 | Throughput TCP loopback | ≥2.000 transaction/s với gói đọc 125 register, không tính UI |
| NFR-PERF-02 | Độ trễ UI | Phản hồi thao tác <100 ms; cập nhật bảng coalesce 10 Hz |
| NFR-PERF-03 | Khởi động | <3 giây tới workspace sẵn sàng (máy SSD, 10.000 tag) |
| NFR-PERF-04 | Bộ nhớ | <300 MB với 10.000 tag, 50 block, traffic 100.000 frame |
| NFR-PERF-05 | Bảng lớn | 10.000 ô cập nhật 10 Hz, CPU UI <30% |
| NFR-PERF-06 | Chart | 12 series @10 Hz, 100.000 điểm, không giật |
| NFR-PERF-07 | Log | ≥5.000 dòng/s, không chặn poll |
| NFR-PERF-08 | Scan | 1.000 địa chỉ trong thời gian hợp lý theo timeout; hủy <1 s |
| NFR-PERF-09 | Kết nối | Hỗ trợ ≥32 connection đồng thời, ≥100 block |
| NFR-PERF-10 | Thời gian chạy | Soak test 30 ngày, rò rỉ bộ nhớ <5% |

**Ghi chú kỹ thuật:** Với serial, throughput bị giới hạn bởi baud và thời gian transaction; không hứa hẹn vượt giới hạn vật lý. Với TCP, cần pipeline/connection pooling hợp lý nhưng **không pipeline trên cùng socket nếu thiết bị không hỗ trợ**; mặc định tuần tự để an toàn, có tùy chọn pipeline cho server hỗ trợ.
>
> **Parity hiệu năng:** mục tiêu là tương đương về khả năng sử dụng/throughput, không đặt mục tiêu bộ nhớ <10 MB như bản C++ của Modbus Poll. .NET 8 + WinForms sẽ dùng nhiều bộ nhớ hơn; ưu tiên ổn định, không treo UI và đạt transaction/s trên loopback.

### 6.2. Độ tin cậy và khả dụng

- Chạy liên tục 24/7; tự phục hồi sau mất mạng/treo thiết bị.
- Không mất dữ liệu log đã flush; workspace autosave.
- Giao dịch đọc/ghi không trộn lẫn giữa các block/link.
- Có cơ chế watchdog cho luồng I/O; không treo UI khi thiết bị không phản hồi.
- Cập nhật phần mềm không làm mất cấu hình; có rollback nếu cập nhật lỗi.

### 6.3. Bảo mật và quyền riêng tư

- API cục bộ chỉ bind `127.0.0.1`/`::1` mặc định; token bắt buộc.
- Secret (token, TLS private key, mật khẩu proxy) lưu trong OS keychain, không plaintext.
- TLS xác thực chứng chỉ mặc định; “allow insecure” phải bật rõ ràng và ghi audit.
- Binary/installer ký số; SBOM và quét dependency trong CI.
- Telemetry mặc định **tắt**; nếu bật phải có consent và mô tả dữ liệu gửi.
- Audit log chống sửa bởi người dùng thường; có thể export.
- Không log secret/giá trị nhạy cảm nếu profile đánh dấu `sensitive`.
- Hành vi mặc định giống Modbus Poll; **tùy chọn** chế độ read-only/write-enable theo connection/thiết bị cho môi trường production.

### 6.4. Khả năng tương thích

- Windows 10/11 x64 (bắt buộc); Windows ARM64 nếu cần.
- Không ưu tiên Linux/macOS trong parity 1.0; nếu cần sau này, cân nhắc Avalonia/WPF cross-platform.
- Tuân thủ Modbus Application Protocol V1.1b3, Modbus over Serial Line V1.02, Modbus TCP V1.0b.
- Tương thích ngược workspace/profile qua migration.
- Hỗ trợ IPv4/IPv6, DNS, Unicode/UTF-8.

### 6.5. Khả năng bảo trì và kiểm thử

- Core protocol tách khỏi UI, có CLI/headless.
- Unit test cho codec/CRC/LRC/word order/scaling/scheduler.
- Integration test với simulator (pymodbus/ModbusPal/Modbus Slave).
- Fuzz test cho parser frame.
- Benchmark tự động cho throughput/latency.
- Mã nguồn có lint/format, CI chạy test trên Windows (và Linux nếu cross-platform).
- Tài liệu kiến trúc, API (OpenAPI), profile schema.

### 6.6. Khả năng truy cập và quốc tế hóa

- Keyboard-only cho luồng chính; focus visible; `AccessibleName`/`AccessibleDescription` cho control WinForms.
- Tương phản màu tối thiểu WCAG 2.1 AA cho text.
- Hỗ trợ scaling UI (100–200%), high DPI.
- Tiếng Việt/Anh; định dạng số/ngày theo locale; timezone hiển thị rõ.
- Không hard-code chuỗi; dùng file resource.

### 6.7. Tài liệu

- Hướng dẫn cài đặt, quick start, hướng dẫn tạo profile, API reference, troubleshooting, mã lỗi.
- Video/onboarding ngắn (tùy chọn).
- Release notes và changelog.

---

## 7. Xử lý lỗi và khôi phục

### 7.1. Modbus exception codes

| Mã | Tên chuẩn | Hiển thị tiếng Việt | Gợi ý xử lý |
|---|---|---|---|
| 01 | Illegal Function | Function không được hỗ trợ | Kiểm tra function code/thiết bị |
| 02 | Illegal Data Address | Địa chỉ dữ liệu không hợp lệ | Kiểm tra địa chỉ/quantity/profile |
| 03 | Illegal Data Value | Giá trị dữ liệu không hợp lệ | Kiểm tra số lượng/giá trị ghi |
| 04 | Server Device Failure | Thiết bị lỗi khi xử lý | Kiểm tra trạng thái thiết bị |
| 05 | Acknowledge | Thiết bị đã nhận, đang xử lý | Chờ và đọc lại |
| 06 | Server Device Busy | Thiết bị bận | Thử lại sau |
| 08 | Memory Parity Error | Lỗi parity bộ nhớ | Kiểm tra thiết bị |
| 0A | Gateway Path Unavailable | Gateway không có đường tới thiết bị | Kiểm tra cấu hình gateway |
| 0B | Gateway Target Failed to Respond | Thiết bị đích không phản hồi | Kiểm tra kết nối/ID |

- Mọi exception PHẢI hiển thị mã + mô tả + frame liên quan (nếu bật debug).
- Exception không được coi là “thành công”; quality của tag chuyển `Exception` (hoặc giữ giá trị cũ với nhãn).
- Thống kê exception theo mã/function/slave.

### 7.2. Lỗi ứng dụng

| Mã | Tình huống | Hiển thị | Khôi phục |
|---|---|---|---|
| `DBI-CONN-001` | Không mở được cổng serial | “Cổng COM đang được dùng hoặc không tồn tại” | Chọn cổng khác/đóng app khác |
| `DBI-CONN-002` | Sai tham số serial | “Driver từ chối cấu hình serial” | Kiểm tra baud/parity/data bits |
| `DBI-CONN-003` | Không kết nối TCP | “Không kết nối được tới host:port” | Kiểm tra IP/mạng/firewall |
| `DBI-CONN-004` | Mất kết nối giữa chừng | “Mất kết nối — đang thử lại” | Tự reconnect; kiểm tra cáp |
| `DBI-PROTO-001` | CRC/LRC sai | “Frame lỗi checksum” | Kiểm tra cấu hình/đường truyền |
| `DBI-PROTO-002` | Độ dài frame sai | “Frame không hợp lệ” | Kiểm tra thiết bị/gateway |
| `DBI-PROTO-003` | Transaction ID không khớp (TCP) | “Phản hồi không khớp request” | Bỏ frame, tăng thống kê lỗi |
| `DBI-PROTO-004` | Unit ID không khớp | “Phản hồi từ slave khác” | Kiểm tra ID/broadcast |
| `DBI-PROTO-005` | Timeout | “Không có phản hồi trong X ms” | Tăng timeout/kiểm tra thiết bị |
| `DBI-WRITE-001` | Ghi bị chặn do read-only | “Chế độ chỉ đọc — bật cho phép ghi” | Bật write-enable |
| `DBI-WRITE-002` | Ghi vượt min/max | “Giá trị ngoài giới hạn” | Nhập lại |
| `DBI-WRITE-003` | Ghi timeout (không rõ kết quả) | “Không xác nhận được ghi” | Đọc lại trước khi ghi lại |
| `DBI-WRITE-004` | Read-back lệch | “Thiết bị không nhận giá trị” | Kiểm tra quyền/địa chỉ/thiết bị |
| `DBI-PROFILE-001` | Profile không khớp thiết bị | “Profile không khớp model/firmware” | Chọn profile khác/ cập nhật |
| `DBI-SCAN-001` | Scan bị hủy | “Đã hủy quét” | Kết quả một phần được giữ |
| `DBI-LOG-001` | Không ghi được file | “Không thể ghi log — kiểm tra quyền/ổ đĩa” | Chọn thư mục khác |
| `DBI-API-001` | Token sai | HTTP 401 | Cấp lại token |

### 7.3. Chính sách retry

| Loại | Retry tự động | Ghi chú |
|---|---|---|
| Đọc (timeout/CRC) | Có, 0–3 lần (mặc định 1 nếu bật) | Không retry exception 01/02/03 |
| Ghi | **Không** | Tránh ghi trùng; hướng dẫn đọc lại |
| Kết nối | Có, backoff | Không spam |
| Scan | Không retry từng địa chỉ quá 1 lần | Tránh kéo dài |
| API call | Tùy client | Server không tự retry ghi |

### 7.4. Nguyên tắc hiển thị lỗi

- Lỗi **không chặn** (timeout lẻ tẻ) → banner/status, không modal.
- Lỗi **cần quyết định** (write timeout, mất kết nối lâu) → dialog có lựa chọn rõ.
- Lỗi **cấu hình** → chỉ rõ trường sai và cách sửa.
- Không bao giờ hiển thị stack trace thô cho người dùng cuối; có nút “Xem chi tiết”/“Sao chép chẩn đoán”.
- Mọi lỗi ghi vào app log với correlation ID để hỗ trợ.

---

## 8. Tiêu chí nghiệm thu và kế hoạch kiểm thử

### 8.1. Chiến lược kiểm thử

| Cấp độ | Phạm vi | Công cụ/đối tượng |
|---|---|---|
| Unit | Codec RTU/ASCII/MBAP, CRC/LRC, word order, scaling, address conversion, scheduler | xUnit (.NET 8) |
| Integration | Transport + protocol + data engine với simulator | xUnit + scripted TcpListener + pymodbus/ModbusPal/Modbus Slave |
| Hardware-in-loop | Thiết bị DBI thật, USB-RS485, gateway | Phòng lab DBI |
| UI/E2E | Luồng kết nối, tạo cửa sổ, ghi, log, chart, OLE | WinAppDriver/White + manual |
| Parity | So sánh hành vi/kết quả với Modbus Poll trên cùng simulator/thiết bị | Checklist parity matrix + golden capture |
| Performance | Throughput, latency, bộ nhớ, soak | Benchmark harness + profiler |
| Security | Auth API, TLS, secret storage, dependency scan | OWASP ZAP (local API), dotnet list package --vulnerable |
| Usability | 5–8 kỹ sư DBI thử nghiệm | Script UAT, SUS score |

### 8.2. Kịch bản nghiệm thu parity

| ID | Kịch bản | Kết quả mong đợi |
|---|---|---|
| AT-01 | Kết nối TCP tới simulator, đọc 10 holding register 1000 ms | Giá trị đúng, cập nhật mỗi giây, quality Good |
| AT-02 | Kết nối RTU 19200-8E1, đọc 10 register | Giá trị đúng, không lỗi CRC |
| AT-03 | Tạo 3 data window khác slave/function, poll đồng thời | Cả 3 cập nhật độc lập, không chặn nhau |
| AT-04 | Đổi format float32 giữa 4 word order | Giá trị hiển thị đúng theo golden vector |
| AT-05 | Ghi single register theo luồng mặc định giống MP | Dialog ghi, response OK, giá trị cập nhật |
| AT-06 | Bật write-enable tùy chọn DBI khi chưa mở khóa | Ghi bị chặn, thông báo rõ |
| AT-07 | Ghi 10 register FC10 | Thành công, response OK |
| AT-08 | Timeout bằng cách trỏ tới IP không tồn tại | Quality Timeout, UI không treo, có thể hủy |
| AT-09 | Exception 02 từ simulator | Hiển thị mã 02 + mô tả, thống kê tăng |
| AT-10 | Lưu workspace, đóng, mở lại | Khôi phục connection/data window/format/layout |
| AT-11 | Log CSV 60 giây, mở bằng Excel | Đúng số dòng/cột, timestamp, quality |
| AT-12 | Traffic monitor trong 100 transaction | Đủ Tx/Rx, decode đúng |
| AT-13 | Test Center gửi frame đọc TCP | Nhận response đúng, checksum đúng |
| AT-14 | Slave scan dải 1–10 | Phát hiện đúng slave giả lập |
| AT-15 | Chạy 8 giờ với 10 data window | Không crash, bộ nhớ ổn định, log đầy đủ |
| AT-16 | Chuyển ngôn ngữ Việt/Anh | UI chính đổi ngôn ngữ, không lỗi layout |
| AT-17 | API đọc giá trị với token | Trả JSON đúng; không token → 401 |
| AT-18 | Rút cáp/mất mạng 30 giây | Chuyển Offline, tự reconnect, dữ liệu Stale |
| AT-19 | MDI: mở 5 data window, cascade/tile, lưu/mở workspace | Đúng vị trí/kích thước/trạng thái |
| AT-20 | 28 format + ASCII + scaling/colors/value names/font | Khớp golden vector và hiển thị đúng |
| AT-21 | Log Excel trực tiếp 1.000 dòng | File `.xlsx` đúng sheet/header/giá trị |
| AT-22 | OLE/COM: VBA/Python đọc 10 register | Trả mảng đúng; format/name/byte order đúng |
| AT-23 | Address Scan và Slave Scan | Kết quả/export đúng; hủy giữa chừng |
| AT-24 | TLS/UDP/RTU-over-TCP (khi driver hỗ trợ) | Đọc/ghi thành công; lỗi cấu hình rõ ràng |
| AT-25 | So sánh trực tiếp với Modbus Poll trên cùng simulator | Cùng giá trị, format, exception, log, chart |

### 8.3. Ma trận kiểm thử giao thức

| Transport | RTU | ASCII | TCP | UDP | RTU over TCP | TLS |
|---|---|---|---|---|---|---|
| Đọc FC01/02/03/04 | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Ghi FC05/06 | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Ghi FC0F/10 | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Exception | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Timeout/reconnect | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Broadcast/ID 0 | ✔ | ✔ | ✔ (ID 0) | ✔ (ID 0) | ✔ | ✔ (ID 0) |

### 8.4. Kiểm thử hiệu năng

- TCP loopback: 125-register read, đo transaction/s, p50/p95/p99.
- Serial: 9600/19200/115200, đo thời gian transaction so với lý thuyết.
- 10.000 tag, 50 block, 10 Hz: CPU/RAM/UI FPS.
- Log 5.000 dòng/s trong 1 giờ: không mất dòng, kích thước file hợp lý.
- Chart 12 series/100.000 điểm: FPS và bộ nhớ.
- Soak 30 ngày: memory leak, file handle, reconnect.

### 8.5. Kiểm thử bảo mật

- API không token/sai token → 401; token hết hạn.
- TLS certificate sai/self-signed → từ chối mặc định.
- Secret không xuất hiện trong workspace/log/diagnostic bundle.
- Kiểm tra path traversal khi import profile/log.
- Kiểm tra injection khi hiển thị/ghi dữ liệu thiết bị (CSV formula injection, log injection).
- Quét dependency và ký số gói cài.

### 8.6. Definition of Done (parity 1.0)

Một hạng mục được coi là hoàn thành khi:

1. Code đã merge, review bởi ít nhất 1 kỹ sư khác.
2. Có unit/integration test tương ứng, CI xanh.
3. Đáp ứng tiêu chí AC của FR.
4. Đã kiểm thử trên ít nhất một simulator và một thiết bị thật (nếu có).
5. Tài liệu người dùng/help được cập nhật.
6. Không có lỗi blocker/critical; lỗi known issue được ghi nhận.
7. Đã kiểm tra hiệu năng không hồi quy.
8. Đã kiểm tra tiếng Việt/Anh và accessibility cơ bản.
9. Đã đối chiếu mục tương ứng trong `modbus-poll-parity-matrix.md` và ghi kết quả test parity.

---

## 9. Roadmap triển khai

> Mục tiêu là **parity 1:1**, nên khối lượng lớn hơn một MVP tối giản. Ước lượng với đội 2 dev .NET + 1 QA + PM/UX bán thời gian: **16–22 tuần** cho parity 1.0; companion Slave và DBI extras thêm 4–6 tuần. Nếu đội nhỏ hơn, tăng thời gian hoặc chia phase.
>
> Thứ tự ưu tiên theo [`modbus-poll-parity-matrix.md`](modbus-poll-parity-matrix.md); không cắt mục P0.

### 9.1. Phase 0 — Driver P0 + khung ứng dụng (3–4 tuần)

**Mục tiêu:** driver đủ nền và app shell chạy được.

- Bổ sung `DBI.Drivers.Modbus` P0: options timeout, response validation, raw PDU, traffic event, FC43/14, exception mapping, ASCII LRC, address/quantity validation.
- Dựng solution WinForms .NET 8: `DBI.ModbusPoll.App`, `.Core`, `.Tests`; MDI shell, menu/toolbar/status bar.
- `ModbusSession`, `LinkWorker`, `ValueCodec` cơ bản; CLI harness.
- Scripted TCP peer + simulator test.
- Chốt schema workspace `.dbipoll` và data window `.dbipollwin`.

**Exit criteria:** CLI và app shell đọc 10 holding register qua TCP/RTU; unit test driver P0 pass; không gọi driver trên UI thread.

### 9.2. Phase 1 — Parity lõi (6–8 tuần)

**Mục tiêu:** các thao tác hằng ngày giống Modbus Poll.

- Serial RTU/ASCII, TCP; timeout/retry/reconnect; nhiều connection.
- Read/Write Definition đầy đủ; MDI data window; scan rate; read/write once; disabled/disable-on-error; rows; hide name; address in cell; PLC base 1; 6-digit.
- Grid: alias, 28 format, format per cell, font, scaling, conditional colors, value names, copy/paste, print/preview.
- Write dialog, multiple write, broadcast, close-on-OK.
- Workspace `.dbipoll`/`.dbipollwin`, autosave; export CSV.
- Log text; traffic; Test Center raw frame + CRC/LRC; address scan/slave scan.
- Status line/exception; F1/Shift+F1; tiếng Việt/Anh.

**Exit criteria:** đạt AT-01..AT-16, AT-18, AT-20, AT-23; so sánh trực tiếp với Modbus Poll trên simulator.

### 9.3. Phase 2 — Parity đầy đủ (6–8 tuần)

**Mục tiêu:** hoàn tất các tính năng Modbus Poll còn lại.

- Excel logging trực tiếp; chart 12 series; chart settings/modes/zoom/export.
- OLE/COM Automation `Application`/`Document`, data properties, formats, colors, save.
- FC08/11/17/22/23; TLS; UDP; RTU/ASCII over TCP/UDP; dynamic write simulation.
- Export `.mbs`; import `.mbw/.mbp` (best-effort).
- Performance tuning; soak test; parity comparison.

**Exit criteria:** đạt AT-17, AT-19, AT-21, AT-22, AT-24, AT-25; mọi mục P0 của parity matrix pass.

### 9.4. Phase 3 — DBI extras + companion Slave (4–6 tuần)

- Device profile/register map DBI; write safety/audit/read-back tùy chọn; diagnostics dashboard; CLI/REST API; alarm/historian (chọn lọc).
- `DBI.ModbusSlave` companion app: TCP/RTU/ASCII server, data windows, value simulation, exception/latency, import/export, traffic/log.
- UAT với kỹ sư DBI; đóng gói installer.

**Exit criteria:** UAT ≥8 người dùng; slave app đọc/ghi được với master; không lỗi critical.

### 9.5. P2 — Mở rộng

- Historian đầy đủ, multi-device dashboard, MQTT/OPC UA bridge, Linux/macOS (nếu cần), license/activation.
- Đánh giá lại nhu cầu và số liệu sử dụng.

### 9.6. Thứ tự ưu tiên nếu nguồn lực hạn chế

1. Driver P0 + Serial/TCP/ASCII + đọc/ghi + MDI + Read/Write Definition.
2. Format/scaling/colors/value names + log text + traffic + Test Center.
3. Workspace + scan + print + status/help.
4. Chart + Excel log + OLE/COM.
5. TLS/UDP/over TCP + FC mở rộng + dynamic simulation.
6. DBI extras + Slave companion.

---

## 10. Rủi ro và câu hỏi mở

### 10.1. Rủi ro

| Rủi ro | Xác suất | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Timing serial trên Windows không chính xác (RTS, inter-frame) | Trung bình | Cao | Dùng I/O native/overlapped, timer độ chính xác cao, thread riêng; khuyến nghị bộ chuyển tự động; test trên nhiều máy |
| Register map DBI chưa sẵn sàng/chưa đầy đủ | Cao | Cao | Làm schema/profile trước; dùng profile mẫu; làm việc sớm với đội sản phẩm |
| Thiết bị có quirks (endianness, exception, timing) | Cao | Trung bình | Profile hóa; test hardware-in-loop; cho phép override timing/format |
| Ghi nhầm thiết bị production | Trung bình | Rất cao | Tùy chọn write-enable; xác nhận; read-back; audit; tag critical |
| Sai độ chính xác 64-bit/word order | Trung bình | Cao | Dùng `long`/`ulong`/`double` native .NET; test golden vector |
| UI chậm với 10.000 ô | Trung bình | Trung bình | DataGridView virtual mode, coalesce update, đo hiệu năng sớm |
| TLS/Modbus Security phức tạp | Trung bình | Trung bình | Bắt buộc parity (Phase 2); dùng thư viện chuẩn; test certificate matrix |
| Scope creep (SCADA/historian/slave) | Cao | Cao | Bám parity matrix; gate bằng Product Owner; roadmap rõ |
| `DBI.Drivers.Modbus` thiếu P0 (timeout, raw PDU, FC mở rộng, validation, LRC) | Cao | Cao | Phase 0 xử lý driver trước khi làm UI; test scripted peer |
| Driver sync gọi trên UI thread gây treo | Cao | Cao | Bắt buộc `LinkWorker`/`Task.Run`; code review; async hóa dần |
| OLE/COM trên .NET phức tạp (registration, bitness) | Trung bình | Trung bình | Phase 2; dùng `ComVisible`/RegAsm; test VBA 32/64-bit |
| MDI WinForms lỗi thời/khó style | Trung bình | Thấp | Chấp nhận vì giống MP; dùng theme nhẹ; test high DPI |
| Driver USB-RS485 kém, mất cổng | Trung bình | Trung bình | Hướng dẫn driver; phát hiện hotplug; log lỗi rõ |
| Xung đột thương hiệu/giấy phép với Modbus Poll | Thấp | Trung bình | Không sao chép mã/UI; dùng tên riêng; review pháp lý |
| Thiếu thiết bị thật để test | Trung bình | Cao | Simulator + mượn thiết bị lab; hardware-in-loop sớm |
| API cục bộ bị lạm dụng | Thấp | Cao | Loopback + token + rate limit + audit |

### 10.2. Câu hỏi mở cần chốt

| # | Câu hỏi | Ảnh hưởng | Đề xuất mặc định |
|---|---|---|---|
| Q1 | DBI gồm những dòng thiết bị/gateway nào? Register map ở đâu? | Profile, test | Cung cấp danh mục + tài liệu register map |
| Q2 | Nền tảng ưu tiên: Windows desktop, web, hay đa nền tảng ngay? | Stack/UX | **Đã chốt:** Windows desktop; WinForms .NET 8 (WPF là thay thế) |
| Q3 | Có cần ghi trên thiết bị production không? Ai được ghi? | Write safety | **Đã chốt:** có; giữ hành vi ghi giống MP + tùy chọn write-enable/audit |
| Q4 | Có cần Modbus slave simulator trong cùng sản phẩm? | Scope | **Đã chốt:** có; companion app P1 |
| Q5 | Quy mô tối đa: bao nhiêu connection/tag/thiết bị? | Hiệu năng | 32 connection, 10.000 tag, 100 block |
| Q6 | Có tích hợp với hệ thống/cloud DBI (MQTT/REST) không? | API/bridge | API cục bộ trước; bridge P2 |
| Q7 | Yêu cầu license/phát hành: nội bộ hay thương mại? | Activation/updater | Chốt với Product Owner |
| Q8 | Có yêu cầu audit/compliance đặc biệt? | Audit/security | Audit ghi bất biến, export |
| Q9 | Có cần Linux/macOS ngay không? | Stack/QA | P2 |
| Q10 | Có cần tiếng Anh ngay từ parity 1.0 không? | i18n | Có, song ngữ Việt/Anh |
| Q11 | Có cần giữ nguyên thói quen/phím tắt Modbus Poll? | UX | **Đã chốt:** làm y chang; giữ toàn bộ phím/menu/dialog chính |
| Q13 | Có cần tương thích file `.mbw/.mbp` của Modbus Poll? | Migration | Best-effort import; không bắt buộc ghi ngược |
| Q14 | Có cần alias ProgID `Mbpoll.Application` ngoài `DBIModbusPoll.Application`? | OLE/VBA | Tùy chọn; chỉ bật nếu không xung đột |
| Q15 | Phiên bản Modbus Poll tham chiếu chính xác (14.x)? | Parity | Dùng 14.1 làm baseline; ghi rõ trong test plan |
| Q12 | Có cần auto-update/ký số ngay? | DevOps | Có nếu phát hành ngoài nội bộ |

---

## 11. Phụ lục

### Phụ lục A — Giới hạn function code và kích thước PDU

| FC | Tên | Quantity tối đa | Ghi chú |
|---|---|---|---|
| 01 | Read Coils | 2000 | Response tối đa 250 byte dữ liệu |
| 02 | Read Discrete Inputs | 2000 | |
| 03 | Read Holding Registers | 125 | 250 byte dữ liệu |
| 04 | Read Input Registers | 125 | |
| 05 | Write Single Coil | 1 | Giá trị 0x0000/0xFF00 |
| 06 | Write Single Register | 1 | 16-bit |
| 08 | Diagnostics | — | Sub-function; serial |
| 0B | Get Comm Event Counter | — | Serial |
| 0F | Write Multiple Coils | 1968 | |
| 10 | Write Multiple Registers | 123 | |
| 11 | Report Server ID | — | Serial |
| 22 (0x16) | Mask Write Register | 1 | AND/OR mask |
| 23 (0x17) | Read/Write Multiple Registers | Read ≤125, Write ≤121 | |
| 43/14 (0x2B/0x0E) | Read Device Identification | — | Object ID/read device ID |

**Kích thước ADU:**

- RTU: tối đa 256 byte (địa chỉ + PDU + CRC).
- ASCII: tối đa 513 ký tự (`:` + hex + LRC + CRLF).
- TCP: MBAP 7 byte + PDU, tối đa 260 byte.

### Phụ lục B — Ma trận 28 định dạng hiển thị

| ID | Nhóm | Định dạng | Số register | Ghi chú |
|---|---|---|---|---|
| F01 | 16-bit | Signed | 1 | −32768..32767 |
| F02 | 16-bit | Unsigned | 1 | 0..65535 |
| F03 | 16-bit | Hex | 1 | `0xFFFF` |
| F04 | 16-bit | Binary | 1 | 16 bit |
| F05 | 32-bit signed | Big-endian (AB CD) | 2 | |
| F06 | 32-bit signed | Little-endian (CD AB) | 2 | |
| F07 | 32-bit signed | Big-endian byte swap (BA DC) | 2 | |
| F08 | 32-bit signed | Little-endian byte swap (DC BA) | 2 | |
| F09 | 32-bit unsigned | Big-endian | 2 | |
| F10 | 32-bit unsigned | Little-endian | 2 | |
| F11 | 32-bit unsigned | Big-endian byte swap | 2 | |
| F12 | 32-bit unsigned | Little-endian byte swap | 2 | |
| F13 | Float32 | Big-endian | 2 | IEEE-754 |
| F14 | Float32 | Little-endian | 2 | |
| F15 | Float32 | Big-endian byte swap | 2 | |
| F16 | Float32 | Little-endian byte swap | 2 | |
| F17 | 64-bit signed | Big-endian | 4 | |
| F18 | 64-bit signed | Little-endian | 4 | |
| F19 | 64-bit signed | Big-endian byte swap | 4 | |
| F20 | 64-bit signed | Little-endian byte swap | 4 | |
| F21 | 64-bit unsigned | Big-endian | 4 | |
| F22 | 64-bit unsigned | Little-endian | 4 | |
| F23 | 64-bit unsigned | Big-endian byte swap | 4 | |
| F24 | 64-bit unsigned | Little-endian byte swap | 4 | |
| F25 | Float64 | Big-endian | 4 | IEEE-754 |
| F26 | Float64 | Little-endian | 4 | |
| F27 | Float64 | Big-endian byte swap | 4 | |
| F28 | Float64 | Little-endian byte swap | 4 | |
| F29* | 16-bit | ASCII-hex | 1 | Tùy chọn bổ sung |

> `*` ASCII-hex là định dạng bổ sung ngoài 28 format lõi, dùng để xem chuỗi ký tự trong register.

**Quy ước word order:**

- **AB CD** — big-endian: register cao trước, byte cao trước.
- **CD AB** — little-endian word: register thấp trước, byte trong register giữ nguyên.
- **BA DC** — big-endian byte swap: đảo byte trong từng register.
- **DC BA** — little-endian byte swap: đảo cả thứ tự register và byte.

### Phụ lục C — Công thức checksum

**CRC16 (Modbus RTU):**

- Polynomial reflected: `0xA001` (poly `0x8005`).
- Initial value: `0xFFFF`.
- Kết quả gửi **byte thấp trước**, byte cao sau.

**LRC (Modbus ASCII):**

- Tính tổng tất cả byte trong khung (không gồm `:` và CRLF).
- LRC = `(256 − (sum & 0xFF)) & 0xFF`.
- Khung: `:` + hex của địa chỉ/PDU/LRC + `\r\n`.

**Khoảng im lặng RTU:**

- 3.5 char time; với baud >19200 dùng 1.75 ms cố định (theo chuẩn).
- Sau khi gửi/nhận, đảm bảo khoảng im lặng trước frame kế tiếp.

### Phụ lục D — Ví dụ chấp nhận (Gherkin)

```gherkin
Feature: Ghi holding register giống Modbus Poll

  Scenario: Ghi thành công theo luồng mặc định
    Given đã kết nối tới thiết bị "Tram 1" qua TCP
    And data window "Thong so" đang đọc holding register
    When tôi double-click ô "Setpoint" và nhập "30.0"
    And tôi xác nhận ghi
    Then ứng dụng gửi FC06 tới địa chỉ tương ứng
    And dialog hiển thị response OK
    And giá trị trên lưới cập nhật "30.0"

  Scenario: DBI write-enable tùy chọn đang tắt
    Given đã bật tùy chọn "Cho phép ghi" cho thiết bị
    And "Cho phép ghi" đang tắt
    When tôi chọn ô "Setpoint" và nhập "30.0"
    Then nút "Ghi" bị vô hiệu
    And ứng dụng hiển thị "Chế độ chỉ đọc — bật cho phép ghi"
    And không có request ghi nào được gửi
```

### Phụ lục E — Tài liệu tham chiếu

- Modbus Organization — Modbus Application Protocol Specification V1.1b3.
- Modbus Organization — Modbus over Serial Line Specification V1.02.
- Modbus Organization — Modbus Messaging on TCP/IP Implementation Guide V1.0b.
- Modbus Organization — Modbus/TCP Security Protocol Specification.
- Witte Software — Modbus Poll User Manual và các trang tính năng (xem `modbus-poll-research.md`).
- pymodbus, ModbusPal, QModMaster, mbpoll (dùng cho kiểm thử/đối chiếu).

---

## Kết luận

Đặc tả này định nghĩa **DBI Modbus Poll** là bản **parity 1:1 với Modbus Poll** trên Windows desktop, dùng lại `DBI.Drivers.Modbus`:

- **Đầy đủ tính năng Modbus Poll**: MDI, Read/Write Definition, 28 format, scaling/colors/value names, workspace, log text/Excel, chart, traffic, Test Center, Address/Slave Scan, OLE/COM, TLS/UDP/over TCP, dynamic write simulation.
- **Chỉ Modbus**, không tích hợp driver khác.
- **WinForms .NET 8** để giữ MDI/menu/dialog giống MP.
- **`DBI.Drivers.Modbus`** là protocol core; mở rộng P0 các khoảng trống (timeout, raw PDU, FC mở rộng, validation, traffic, LRC).
- **DBI extras tùy chọn**: device profile, write safety/audit, diagnostics, CLI/API, tiếng Việt.
- **Companion `DBI Modbus Slave`** dùng chung protocol core.

Các mục cần chốt trước Phase 0: register map DBI, phiên bản Modbus Poll baseline (14.1), và có bật alias ProgID `Mbpoll.Application` hay không.

