# DBI Modbus Poll

Tài liệu nghiên cứu và đặc tả để xây dựng **DBI Modbus Poll** — bản **làm y chang Modbus Poll** (Witte Software 14.x) trên **Windows desktop .NET 8**, dùng lại thư viện **DBI.Drivers.Modbus**, chỉ phục vụ Modbus.

## Mục tiêu

- **Parity 1:1** với Modbus Poll: cùng chức năng, workflow, menu, dialog, phím tắt và hành vi.
- Engine dùng **DBI.Drivers.Modbus** (TCP/RTU/ASCII), mở rộng các khoảng trống cần thiết.
- UI **WinForms .NET 8** (khuyến nghị để giống MDI/Win32 của Modbus Poll) hoặc WPF.
- Có ghi trên thiết bị production với cơ chế an toàn tùy chọn.
- Có **DBI Modbus Slave** companion app dùng chung protocol core.

## Nội dung

| Tài liệu | Mô tả |
|---|---|
| [`docs/modbus-poll-parity-matrix.md`](docs/modbus-poll-parity-matrix.md) | **Ma trận parity 1:1**: toàn bộ tính năng Modbus Poll, hành vi yêu cầu, ưu tiên, ghi chú driver |
| [`docs/modbus-poll-research.md`](docs/modbus-poll-research.md) | Khảo sát Modbus Poll: kiến trúc, chức năng, điểm mạnh/yếu, so sánh công cụ khác |
| [`docs/dbi-modbus-poll-spec.md`](docs/dbi-modbus-poll-spec.md) | Đặc tả chức năng chi tiết: phạm vi, kiến trúc, dữ liệu, FR/NFR, UX, nghiệm thu, roadmap |
| [`docs/dbi-driver-integration.md`](docs/dbi-driver-integration.md) | Phân tích `DBI.Drivers.Modbus`: API hiện có, khoảng trống, đề xuất mở rộng, cách tích hợp |
| [`docs/IMPLEMENTATION-PROMPT.md`](docs/IMPLEMENTATION-PROMPT.md) | Prompt giao việc cho AI/dev khác: mục tiêu, quyết định đã chốt, Phase 0, quy tắc code, DoD |
| [`docs/templates/dbi-device-profile.example.json`](docs/templates/dbi-device-profile.example.json) | Profile thiết bị DBI mẫu (tính năng bổ sung, không bắt buộc cho parity) |
| [`docs/templates/register-map.example.csv`](docs/templates/register-map.example.csv) | Register map CSV mẫu |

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
