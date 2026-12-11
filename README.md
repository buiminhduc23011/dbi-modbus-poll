# DBI Modbus Poll

Tài liệu nghiên cứu và đặc tả để xây dựng **DBI Modbus Poll** — bản **làm y chang Modbus Poll** (Witte Software 14.x) trên **Windows desktop .NET 8**, dùng lại thư viện **DBI.Drivers.Modbus**, chỉ phục vụ Modbus.

## Mục tiêu

- **Parity 1:1** với Modbus Poll: cùng chức năng, workflow, menu, dialog, phím tắt và hành vi.
- Engine dùng **DBI.Drivers.Modbus** (TCP/RTU/ASCII), mở rộng các khoảng trống cần thiết.
- UI **WinForms .NET 8** (khuyến nghị để giống MDI/Win32 của Modbus Poll) hoặc WPF.
- Có ghi trên thiết bị production với cơ chế an toàn tùy chọn.
- Có **DBI Modbus Slave** companion app dùng chung protocol core.

## Quyết định đã chốt

1. **Làm y chang Modbus Poll** — không cắt bớt tính năng; mọi mục P0 trong parity matrix phải có.
2. **Chỉ Modbus** — không tích hợp Delta/Omron/Mitsubishi/Siemens hay fieldbus khác.
3. **Windows desktop** — .NET 8; WinForms (khuyến nghị) hoặc WPF.
4. **Dùng lại `DBI.Drivers.Modbus`** — không viết lại protocol engine; mở rộng P0 (timeout, raw PDU, FC mở rộng, validation, traffic hook, LRC).
5. **Có ghi production** — write safety/audit là tùy chọn bổ sung, không thay đổi hành vi mặc định giống MP.
6. **Có slave simulator** — companion app `DBI Modbus Slave`, dùng chung core, triển khai sau bản parity master.

## Trạng thái

- **Phiên bản tài liệu:** 0.3 (Draft — parity 1:1)
- **Ngày:** 11/12/2026
- **Nền tảng:** Windows 10/11 x64, .NET 8
- **Protocol core:** `DBI.Drivers.Modbus` 1.1.1 (MIT)
- **UI:** WinForms .NET 8 (khuyến nghị) / WPF (thay thế)

> Tài liệu không sao chép mã nguồn hay tài sản của Witte Software; chỉ mô tả hành vi chức năng để triển khai sản phẩm độc lập của DBI.
