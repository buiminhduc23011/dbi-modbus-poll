# DBI Modbus Poll

Tài liệu nghiên cứu và đặc tả để xây dựng **DBI Modbus Poll** — bản **làm y chang Modbus Poll** (Witte Software 14.x) trên **Windows desktop .NET 8**, dùng lại thư viện **DBI.Drivers.Modbus**, chỉ phục vụ Modbus.

## Mục tiêu

- **Parity 1:1** với Modbus Poll: cùng chức năng, workflow, menu, dialog, phím tắt và hành vi.
- Engine dùng **DBI.Drivers.Modbus** (TCP/RTU/ASCII), mở rộng các khoảng trống cần thiết.
- UI **WinForms .NET 8** (khuyến nghị để giống MDI/Win32 của Modbus Poll) hoặc WPF.
- Có ghi trên thiết bị production với cơ chế an toàn tùy chọn.
- Có **DBI Modbus Slave** companion app (repo riêng `dbi-modbus-slave`) dùng chung protocol core.

## Quyết định đã chốt

1. **Làm y chang Modbus Poll** — không cắt bớt tính năng; mọi mục P0 trong parity matrix phải có.
2. **Chỉ Modbus** — không tích hợp Delta/Omron/Mitsubishi/Siemens hay fieldbus khác.
3. **Windows desktop** — .NET 8; WinForms (khuyến nghị) hoặc WPF.
4. **Dùng lại `DBI.Drivers.Modbus`** — không viết lại protocol engine; mở rộng P0 (timeout, raw PDU, FC mở rộng, validation, traffic hook, LRC).
5. **Có ghi production** — write safety/audit là tùy chọn bổ sung, không thay đổi hành vi mặc định giống MP.
6. **Có slave simulator** — companion app `DBI Modbus Slave` (repo riêng `dbi-modbus-slave`), dùng chung core, triển khai sau bản parity master.

## Trạng thái

- **Phiên bản tài liệu:** 0.3 (Draft — parity 1:1)
- **Phiên bản app:** 0.1.0 (`Directory.Build.props`)
- **Ngày:** 11/12/2026
- **Nền tảng:** Windows 10/11 x64, .NET 8
- **Protocol core:** `DBI.Drivers.Modbus` 1.1.1 (MIT)
- **UI:** WinForms .NET 8 (khuyến nghị) / WPF (thay thế)

## Phiên bản & đóng gói

- **Một nguồn version duy nhất:** `Directory.Build.props` (`<Version>` và `<ReleaseDate>`). Footer, About dialog, tên file cài và mục Programs & Features đều lấy từ đây.
- **Footer:** hiển thị `v<version> | Released: <dd/MM/yyyy> | Design by DBI · dbivn.com`; bấm vào mở [https://dbivn.com/](https://dbivn.com/).
- **About:** menu `Help → About DBI Modbus Poll` hiển thị version, runtime, hệ điều hành, protocol engine, bản quyền và link DBI. App Slave có About riêng trong repo `dbi-modbus-slave`.
- **Build bộ cài:**

  ```powershell
  powershell -ExecutionPolicy Bypass -File build/build-installer.ps1
  ```

  Script publish self-contained `win-x64` cho `DBI Modbus Poll`, sau đó gọi Inno Setup (6/7) để tạo:

  ```text
  artifacts/installer/DBI-ModbusPoll-Setup-<version>.exe
  ```

  Bộ cài này **chỉ gồm DBI Modbus Poll**. `DBI Modbus Slave` được build/cài từ repo riêng `dbi-modbus-slave`.

  Tùy chọn: `-Version 0.2.0` để ghi đè version, `-SkipTests`, `-SkipInstaller`, `-Configuration Debug`.
- **Nâng version:** sửa `<Version>` và `<ReleaseDate>` trong `Directory.Build.props` rồi chạy lại script. Không cần sửa `.iss`.

> Tài liệu không sao chép mã nguồn hay tài sản của Witte Software; chỉ mô tả hành vi chức năng để triển khai sản phẩm độc lập của DBI.
