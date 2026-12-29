<p align="center">
  <img src="docs/images/hero.svg" alt="dbi-modbus-poll" width="100%">
</p>

<p align="center"><img alt="Windows" src="https://img.shields.io/badge/Windows-0078D4?style=for-the-badge&logo=windows&logoColor=white"> <img alt=".NET 8" src="https://img.shields.io/badge/.NET%208-512BD4?style=for-the-badge&logo=dotnet&logoColor=white"> <img alt="Modbus TCP · RTU · ASCII" src="https://img.shields.io/badge/Modbus%20TCP%20·%20RTU%20·%20ASCII-0B1F4B?style=for-the-badge"> <img alt="MDI · CLI" src="https://img.shields.io/badge/MDI%20·%20CLI-059669?style=for-the-badge"></p>

---

# DBI Modbus Poll

**Ứng dụng Modbus master cho Windows: đọc/ghi thanh ghi, giám sát nhiều thiết bị và chẩn đoán đường truyền trong một giao diện MDI quen thuộc.**

DBI Modbus Poll là công cụ desktop .NET 8 dành cho kỹ sư tự động hóa, kỹ thuật viên bảo trì và tester hệ thống Modbus. Ứng dụng mở từng cửa sổ dữ liệu độc lập theo thiết bị, lưu toàn bộ bố cục thành workspace `.dbipoll`, hỗ trợ ghi an toàn có kiểm chứng và cung cấp cả CLI cho script/CI.

## Giao diện

<p align="center"><img src="docs/images/modbus-poll-ui.jpg" alt="DBI Modbus Poll — cửa sổ dữ liệu Modbus master" width="100%"></p>

<p align="center"><em>DBI Modbus Poll — cửa sổ dữ liệu Modbus master</em></p>

## Tính năng nổi bật

### Kết nối Modbus đa dạng

- **Modbus TCP**, **TCP/TLS** (kèm tùy chọn chứng chỉ client và cảnh báo chứng chỉ không an toàn), **Modbus UDP**, **RTU-over-TCP**.
- **Modbus RTU** và **Modbus ASCII** qua cổng serial: cấu hình baud, dữ liệu, parity, stop bit, flow control, RTS trước/sau truyền, DTR, RTS toggle RS-485, remove local echo.
- Timeout kết nối/phản hồi, delay giữa các lần poll, số lần thử lại, TCP keepalive, tự kết nối lại và danh sách kết nối gần đây.

### Cửa sổ dữ liệu và hiển thị

- Nhiều cửa sổ dữ liệu MDI độc lập; mỗi cửa sổ có bảng địa chỉ, alias/tên, giá trị, định dạng, trạng thái Tx/Err/ID/scan rate/latency.
- **29 định dạng hiển thị** cho thanh ghi và bit, đổi hệ cơ số, địa chỉ PLC base 1, địa chỉ 6 chữ số, hiển thị địa chỉ trong ô, ẩn cột tên.
- **Linear scaling** quy đổi giá trị thô sang đơn vị kỹ thuật, kèm tùy chọn hiển thị giá trị thô bên cạnh.
- **Conditional colors** tô màu theo ngưỡng và **Value Names** ánh xạ giá trị sang nhãn, hỗ trợ nhập/xuất bảng ánh xạ.
- Tìm kiếm theo địa chỉ, tên hoặc giá trị; in và xem trước bản in.

### Đọc/ghi và chẩn đoán

- Định nghĩa đọc/ghi cho Coils, Discrete Inputs, Holding Registers và Input Registers; chế độ đọc một lần (F6), poll liên tục, tạm dừng/tiếp tục.
- **Write Value** có xác nhận, **Test Center**, **Dynamic Write Simulation**, quét dải địa chỉ và quét Slave ID.
- **Extended Functions**: FC08, FC11, FC17, FC22, FC23 và FC43-14 (Read Device Identification).
- **Write Safety & Audit Policy**: khóa ghi bằng chế độ Write-Enable, giới hạn min/max theo profile, đọc lại sau khi ghi để xác minh và ghi nhật ký audit JSONL.
- **Communication Traffic Monitor**: xem gói tin Tx/Rx, giải mã PDU, lọc theo nội dung/Unit/FC/địa chỉ, đếm lỗi và độ trễ.

### Ghi log và biểu đồ

- Ghi log văn bản và log **Excel (.xlsx)**: chỉ ghi khi giá trị đổi, ghi lỗi, ngày/giờ/mili-giây, tiêu đề, nối tệp, tự động flush, tạo tệp mới lúc nửa đêm, chia dòng/sheet và chọn khoảng ghi.
- **Biểu đồ thời gian thực** tối đa 12 series: dừng/tiếp tục/khởi động lại, tự động pan, reset zoom, thống kê min/avg/max, xuất CSV/PNG.

### Workspace, tự động hóa và tích hợp

- Lưu/mở từng cửa sổ `.dbipollwin` và toàn bộ workspace `.dbipoll`; xuất CSV, xuất `.mbs`, nhập profile thiết bị DBI.
- **COM Automation API** (`DBI.ModbusPoll.Automation`) cho phép điều khiển từ script/PowerShell.
- **CLI** chạy không cần giao diện, hỗ trợ đầu ra JSON.

## Bắt đầu nhanh

Yêu cầu Windows 10/11 x64. Bản cài self-contained đã kèm .NET 8 runtime.

```powershell
powershell -ExecutionPolicy Bypass -File build/build-installer.ps1
```

Bộ cài được tạo tại `artifacts/installer/DBI-ModbusPoll-Setup-<version>.exe`. Tùy chọn: `-Version 0.2.0`, `-Configuration Debug`, `-SkipTests`, `-SkipInstaller`.

### CLI

```text
tcp|udp|rtu-tcp|rtu|ascii read|read-ir|read-coils|read-di <host|portName> <port|baud> <unit> <address> <count> [--json]
tcp|udp|rtu-tcp|rtu|ascii write|write-coil <host|portName> <port|baud> <unit> <address> <value> [--json]
tcp|udp|rtu-tcp|rtu|ascii device-id <host|portName> <port|baud> <unit> [--json]
tcp|udp|rtu-tcp|rtu|ascii scan-slave <host|portName> <port|baud> <startId> <endId> [--json]
```

## Thông tin sản phẩm

- **Nền tảng:** Windows 10/11 x64 · .NET 8 · WinForms MDI
- **Engine giao thức:** `DBI.Drivers.Modbus`
- **Ứng dụng đồng hành:** [DBI Modbus Slave](../dbi-modbus-slave) để mô phỏng thiết bị Modbus khi thử nghiệm
- **Website:** [dbivn.com](https://dbivn.com)

Phím tắt nhanh: `F3` kết nối, `F8` định nghĩa đọc/ghi, `F6` đọc một lần, `Alt+R` biểu đồ, `Alt+T` Test Center, `Alt+A` quét địa chỉ, `Alt+L` log văn bản, `Alt+X` log Excel, `F1` trợ giúp.

---

<p align="center"><img src="docs/images/dbi-logo.png" alt="DBI" height="36"> <strong>DBI</strong> · <a href="https://dbivn.com">dbivn.com</a></p>
