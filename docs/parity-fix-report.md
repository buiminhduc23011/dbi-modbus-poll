# Báo cáo kiểm chứng P0

Cả năm phase đều chạy build Debug, test Poll và build Release trước khi chuyển tiếp. Mỗi build nghiệm thu của solution có 0 warning và 0 error. Ma trận hiện ghi 39 mục P0 Done, 38 Partial. Trạng thái Partial bao gồm các luồng đã có code nhưng còn thiếu đối chiếu thực tế.

## Lệnh dùng sau mỗi phase

```powershell
dotnet build DBI.ModbusPoll.sln -c Debug
dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj --no-build
dotnet build DBI.ModbusPoll.sln -c Release
```

Khi sửa driver, chạy thêm `dotnet test ../DBI/src/DBI.Server.Tests/DBI.Server.Tests.csproj`. Sau Phase 5 chạy lại test Poll bằng `-c Release --no-build`. Repo Poll tham chiếu trực tiếp project driver trong repo DBI bên cạnh. Bản build này cần cả hai commit driver `6b248a3` và `e66db12`.

## Phase 1 · Connection và transport

Poll `9844b6b`, driver `6b248a3`. Poll 40/40, Server 219/219. Hai TCP slave có dữ liệu khác nhau, mở lại workspace và ngắt riêng từng link. Peer im lặng nhận đúng FC06 unit 0 trong giới hạn 200 ms. Kiểm tra sáu FC mở rộng qua adapter RTU/ASCII giả và kiểm tra KeepAlive trên socket đang kết nối. Chưa đo điện áp hoặc timing trên USB-RS485. Build của repo Server có cảnh báo ngoài project Modbus.

Tệp Poll: `plan-phase1.md`, `src/DBI.ModbusPoll.App/ConnectionDialog.cs`, `src/DBI.ModbusPoll.App/DataWindowForm.cs`, `src/DBI.ModbusPoll.App/Form1.cs`, `src/DBI.ModbusPoll.App/TestCenterForm.cs`, `src/DBI.ModbusPoll.App/WriteDialog.cs`, `src/DBI.ModbusPoll.Core/AdvancedTransports.cs`, `src/DBI.ModbusPoll.Core/ConnectionManager.cs`, `src/DBI.ModbusPoll.Core/ConnectionProfile.cs`, `src/DBI.ModbusPoll.Core/ConnectionSupervisor.cs`, `src/DBI.ModbusPoll.Core/ModbusSession.cs`, `src/DBI.ModbusPoll.Core/PollScheduler.cs`, `src/DBI.ModbusPoll.Tests/PhaseOneTests.cs`.

Tệp driver: `src/DBI.Drivers.Modbus/ASCII/ModbusASCIIMaster.cs`, `src/DBI.Drivers.Modbus/Comm/ModbusConnectionOptions.cs`, `src/DBI.Drivers.Modbus/Comm/ModbusEthernetAdapter.cs`, `src/DBI.Drivers.Modbus/Comm/ModbusSerialPortAdapter.cs`, `src/DBI.Drivers.Modbus/RTU/ModbusRTUMaster.cs`, `src/DBI.Drivers.Modbus/TCP/ModbusTCPMaster.cs`.

## Phase 2 · Workspace, chart và log

`d3f31c2`. Poll 41/41. Test serialize/deserialize kiểm tra series, right axis, màu, offset, visibility và cấu hình log. Workspace mở lại với logger dừng. Dữ liệu điểm biểu đồ là dữ liệu thời gian chạy.

Tệp: `src/DBI.ModbusPoll.App/ChartForm.cs`, `src/DBI.ModbusPoll.App/Form1.cs`, `src/DBI.ModbusPoll.App/LogAndSimDialogs.cs`, `src/DBI.ModbusPoll.Core/WorkspaceService.cs`, `src/DBI.ModbusPoll.Tests/WorkspaceAndLoggingTests.cs`.

## Phase 3 · Grid và ghi giá trị

`bff5fe5`. Poll 43/43. Test ghi năm coil và năm register xác nhận giá trị tại TCP slave và bộ đếm một giao dịch mỗi lần gửi. Planner kiểm tra vùng không liên tục trước khi ghi, giữ format và scaling theo ô. Clipboard nhiều cột từ Excel và nhập liệu thủ công trong từng format vẫn cần nghiệm thu desktop.

Tệp: `src/DBI.ModbusPoll.App/CellConfigDialogs.cs`, `src/DBI.ModbusPoll.App/DataWindowForm.cs`, `src/DBI.ModbusPoll.App/Form1.cs`, `src/DBI.ModbusPoll.App/WriteDialog.cs`, `src/DBI.ModbusPoll.Core/DisplayFormat.cs`, `src/DBI.ModbusPoll.Core/WritePlanner.cs`, `src/DBI.ModbusPoll.Tests/WritePlannerTests.cs`.

## Phase 4 · Automation

`321468d`. Poll 46/46. Test reflection kiểm tra ProgID, ComVisible và interface dispatch. Smoke test dùng Windows PowerShell x64 trong tiến trình riêng, đăng ký COM theo user, gọi cả hai ProgID và đường Application.NewDocument. Ghi giá trị 123 vào holding register 0 rồi đọc lại từ TCP peer trên loopback. Đã gỡ đăng ký thử. Chưa kiểm tra Office x86, VBA hoặc tương thích script hiện hữu của Modbus Poll.

Tệp: `DBI.ModbusPoll.sln`, `docs/automation.md`, `src/DBI.ModbusPoll.Automation/Application.cs`, `src/DBI.ModbusPoll.Automation/Automation.idl`, `src/DBI.ModbusPoll.Automation/Automation.tlb`, `src/DBI.ModbusPoll.Automation/DBI.ModbusPoll.Automation.csproj`, `src/DBI.ModbusPoll.Automation/DispatchInterfaces.cs`, `src/DBI.ModbusPoll.Automation/Document.cs`, `src/DBI.ModbusPoll.Automation/Register-Automation.ps1`, `src/DBI.ModbusPoll.Tests/AutomationTests.cs`, `src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj`.

## Phase 5 · Excel live và desktop

`bd86948`, driver `e66db12`. Poll Debug và Release đều 49/49, Server 219/219. Test đọc XML trong workbook khi logger đang chạy và xác nhận timer xuất file sau khoảng năm giây. Excel desktop trên Windows mở file smoke và trả giá trị số 321 từ ô B2. Nếu Excel giữ khóa đích, lần flush sau sẽ thử lại; khi dừng, UI báo lỗi để người dùng đóng file và lưu tiếp.

Test WinForms STA lọc 2.000 hàng dưới hai giây, kiểm tra font của ô, phục hồi 12 series và mở nội dung trợ giúp chart. Một smoke run Release trên loopback dùng 100 lần khởi động và 5.000 lần FC03 đọc một register, đạt 14.333 giao dịch/giây. Chưa có replay cho mọi tổ hợp Shift+F1, save/cancel, thu nhỏ/phóng to trên Windows 10 và 11.

Tệp Poll: `docs/modbus-poll-parity-matrix.md`, `src/DBI.ModbusPoll.App/ChartForm.cs`, `src/DBI.ModbusPoll.App/ConnectionDialog.cs`, `src/DBI.ModbusPoll.App/ContextHelp.cs`, `src/DBI.ModbusPoll.App/DataWindowForm.cs`, `src/DBI.ModbusPoll.App/Form1.cs`, `src/DBI.ModbusPoll.App/LogAndSimDialogs.cs`, `src/DBI.ModbusPoll.App/Program.cs`, `src/DBI.ModbusPoll.App/ReadWriteDefinitionDialog.cs`, `src/DBI.ModbusPoll.App/ScanDialog.cs`, `src/DBI.ModbusPoll.App/TestCenterForm.cs`, `src/DBI.ModbusPoll.App/TrafficMonitorForm.cs`, `src/DBI.ModbusPoll.App/WriteDialog.cs`, `src/DBI.ModbusPoll.Automation/Register-Automation.ps1`, `src/DBI.ModbusPoll.Core/AdvancedTransports.cs`, `src/DBI.ModbusPoll.Core/ConnectionProfile.cs`, `src/DBI.ModbusPoll.Core/ConnectionSupervisor.cs`, `src/DBI.ModbusPoll.Core/LinkWorker.cs`, `src/DBI.ModbusPoll.Core/LoggingService.cs`, `src/DBI.ModbusPoll.Core/ModbusSession.cs`, `src/DBI.ModbusPoll.Core/PollScheduler.cs`, `src/DBI.ModbusPoll.Core/ScanService.cs`, `src/DBI.ModbusPoll.Core/WorkspaceService.cs`, `src/DBI.ModbusPoll.Tests/DesktopParityTests.cs`, `src/DBI.ModbusPoll.Tests/DisplayAndAddressTests.cs`, `src/DBI.ModbusPoll.Tests/LinkWorkerTests.cs`, `src/DBI.ModbusPoll.Tests/WorkspaceAndLoggingTests.cs`.

Tệp driver: `src/DBI.Drivers.Modbus/ASCII/ModbusASCIIMaster.cs`, `src/DBI.Drivers.Modbus/Comm/ModbusConnectionOptions.cs`, `src/DBI.Drivers.Modbus/Comm/ModbusSerialPortAdapter.cs`, `src/DBI.Drivers.Modbus/RTU/ModbusRTUMaster.cs`.

## Review fixes

- Recent connections được nạp một lần. Khi kết nối, `RecentConnectionList.Merge` đưa profile vừa dùng lên đầu, giữ thứ tự các Id khác và giới hạn 10 mục. Danh sách cũ có bản trùng cũng được lọc khi mở ứng dụng.
- Lần kết nối đầu trả về `true` khi thành công. Nếu thất bại và bật auto-reconnect, manager trả về `false`, giữ session và nguyên nhân lỗi. Form báo lỗi một lần và cập nhật status bar khi vòng thử lại đổi trạng thái. Khi tắt auto-reconnect, manager gỡ session và ném lại exception.
- Thêm 5 test danh sách recent và 3 test TCP loopback cho hai nhánh lỗi, việc dispose và đường thành công có ghi/đọc register. Trên worktree sạch tại `b5cecb8`, build Debug và Release đều đạt 0 warning, 0 error. Mỗi cấu hình pass 57/57 test (49 cũ, 8 mới), 0 skip. Chưa chạy kịch bản tương tác trực tiếp với menu recent và hộp thoại lỗi.

## Nghiệm thu tiếp

Ưu tiên đo RTS/echo/flow control bằng USB-RS485, chạy peer TLS có chứng chỉ và peer IPv6, kiểm tra các tunnel bị phân đoạn, sau đó chạy kịch bản VBA và MDI trên Windows 10/11. Danh sách từng mục, lý do và phép kiểm tra tiếp theo nằm trong [ma trận parity](modbus-poll-parity-matrix.md). Hướng dẫn đăng ký COM và chạy ví dụ nằm trong [automation](automation.md).
