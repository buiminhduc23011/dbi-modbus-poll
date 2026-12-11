# Prompt giao việc — sửa các lỗi còn lại sau rà soát

## 0. Vai trò và phạm vi

Bạn là **senior .NET engineer** làm việc trực tiếp trong repo:

```text
C:\Users\ducbu\Documents\GitHub\dbi-modbus-poll
```

Repo đã hoàn tất 5 phase parity với Modbus Poll và đang **sạch, build pass, 49/49 test pass**:

```text
dotnet build DBI.ModbusPoll.sln -c Debug     -> 0 warning / 0 error
dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj --no-build -> 49/49
dotnet build DBI.ModbusPoll.sln -c Release   -> 0 warning / 0 error
```

Nhiệm vụ của bạn **không phải làm lại parity**. Chỉ sửa đúng các lỗi thực tế còn lại dưới đây, thêm test, không phá hành vi hiện có.

Trước khi code, bắt buộc đọc:

- `src/DBI.ModbusPoll.App/Form1.cs`
- `src/DBI.ModbusPoll.Core/ConnectionManager.cs`
- `src/DBI.ModbusPoll.Core/ConnectionSupervisor.cs`
- `src/DBI.ModbusPoll.Core/ConnectionProfile.cs`
- `src/DBI.ModbusPoll.Tests/PhaseOneTests.cs`
- `src/DBI.ModbusPoll.Tests/LinkWorkerTests.cs`
- `docs/parity-fix-report.md`
- `docs/modbus-poll-parity-matrix.md`

Không sửa repo driver `C:\Users\ducbu\Documents\GitHub\DBI` trừ khi thật sự cần; các lỗi dưới đây nằm trong repo poll.

---

## 1. Lỗi 1 — Recent connections bị nhân bản

### Hiện trạng

`Form1` nạp danh sách recent trong constructor:

- `src/DBI.ModbusPoll.App/Form1.cs` khoảng dòng 45-50: đọc `RecentPath` và `AddRange` vào `_recentConnections`.

Nhưng mỗi lần connect lại đọc file và `AddRange` thêm lần nữa:

- `Form1.cs` khoảng dòng 297-305 trong `ConnectProfileAsync`.

Hệ quả:

- Danh sách recent bị trùng.
- Cap 10 mục làm các connection cũ bị đẩy mất.
- File `recent.connections.json` ngày càng nhiều bản ghi trùng.

### Yêu cầu sửa

1. Tạo helper thuần trong Core để test được, ví dụ:

```csharp
// src/DBI.ModbusPoll.Core/RecentConnectionList.cs
public static class RecentConnectionList
{
    public static List<ConnectionProfile> Merge(
        IEnumerable<ConnectionProfile> existing,
        ConnectionProfile newest,
        int max = 10);
}
```

Ngữ nghĩa:

- Dedup theo `ConnectionProfile.Id`.
- Mục mới nhất đứng đầu.
- Nếu `Id` đã tồn tại, thay bằng instance mới và giữ nó ở đầu.
- Giữ thứ tự các mục còn lại.
- Cắt tối đa `max` (mặc định 10).

2. Trong `Form1`:

- Tách hàm `LoadRecentConnections()`: `Clear()` rồi nạp file (nếu có).
- Gọi hàm này trong constructor.
- Trong `ConnectProfileAsync`, **không** `AddRange` file lần nữa; chỉ:
  - đảm bảo recent đã được nạp,
  - `_recentConnections = RecentConnectionList.Merge(_recentConnections, _activeProfile.Clone());`
  - ghi file một lần.
- Không để exception đọc/ghi file làm hỏng luồng connect.

3. Test mới trong `src/DBI.ModbusPoll.Tests/` (ví dụ `RecentConnectionTests.cs`):

- Rỗng + A → `[A]`.
- `[A,B]` + C → `[C,A,B]`.
- `[A,B]` + A mới → `[A,B]` với instance mới.
- Danh sách có bản trùng → còn một bản mỗi `Id`.
- 12 mục + mới → còn 10, mục mới đầu tiên.

### Acceptance

- Connect lần lượt 3 profile khác nhau: menu `Recent connections` hiển thị mỗi profile đúng một lần, mới nhất ở đầu.
- Connect lại cùng profile: không tạo bản trùng, chỉ đưa lên đầu.
- Đóng/mở app: danh sách vẫn không trùng.

---

## 2. Lỗi 2 — Lỗi kết nối ban đầu bị nuốt khi AutoReconnect = true

### Hiện trạng

`ConnectionSupervisor.ConnectAndMonitorAsync` (`src/DBI.ModbusPoll.Core/ConnectionSupervisor.cs` khoảng dòng 22-43):

- Bắt exception khi connect.
- Chỉ phát `StatusMessage`.
- Nếu `AutoReconnect = true` thì **không rethrow**, sau đó chạy vòng reconnect ngầm.

`ConnectionManager.ConnectAsync` không subscribe `StatusMessage`, nên trả về bình thường dù connect thất bại.

`Form1.ConnectProfileAsync` chỉ hiện `MessageBox` khi `ConnectAsync` ném exception, nên người dùng không thấy lỗi kết nối ban đầu; chỉ status bar đổi thành `Error`.

### Yêu cầu sửa

Thiết kế tối thiểu, không phá auto-reconnect:

1. Cho `ConnectionSupervisor.ConnectAndMonitorAsync` trả về `Task<bool>`:
   - `true` nếu kết nối đầu thành công.
   - `false` nếu thất bại nhưng `AutoReconnect = true` (vẫn giữ vòng reconnect ngầm).
   - Nếu `AutoReconnect = false`: vẫn `throw` như hiện tại.

2. Thêm property để UI lấy được lý do:

```csharp
public Exception? LastConnectError { get; private set; }
```

Gán trong catch.

3. `ConnectionManager.ConnectAsync` trả về `Task<bool>`:
   - `false` khi supervisor trả `false`.
   - Nếu throw (non-auto), giữ nguyên hành vi `RemoveAsync` rồi rethrow.
   - Thêm event `StatusMessage` (hoặc tương đương) forward từ supervisor để UI cập nhật trạng thái; không bắt buộc nếu chỉ dùng `LastConnectError`.

4. `Form1.ConnectProfileAsync`:

- `bool ok = await _connections.ConnectAsync(_activeProfile);`
- Nếu `!ok`, hiện **một** `MessageBox` rõ ràng, ví dụ:

```text
Cannot connect to <Summary>.
<error>
Auto-reconnect is enabled; retrying in the background.
```

- Không hiện MessageBox lặp lại từ vòng reconnect ngầm. Vòng reconnect chỉ cập nhật status bar/hint.
- Đảm bảo mọi cập nhật UI từ event nền đều marshal về UI thread (`InvokeRequired` / `BeginInvoke`).
- `UpdateStatusBar()` vẫn hiển thị `Error`/`Disconnected` đúng.

5. Nếu thêm event `StatusMessage` trên `ConnectionManager`, forward trong `ConnectAsync` khi tạo supervisor và unsubscribe/cleanup khi remove (không bắt buộc nếu dùng cách khác, miễn không rò rỉ).

### Test mới

Thêm vào `PhaseOneTests.cs` hoặc file mới `ConnectionFailureTests.cs`:

1. **Non-auto-reconnect**:
   - Profile TCP tới `127.0.0.1` port đóng, `ConnectTimeoutMs = 500`, `AutoReconnect = false`.
   - `await Assert.ThrowsAnyAsync<Exception>(() => manager.ConnectAsync(profile))`.
   - `manager.GetSession(profile.Id)` phải là `null` (link đã bị remove).

2. **Auto-reconnect**:
   - Cùng endpoint đóng, `AutoReconnect = true`.
   - `bool ok = await manager.ConnectAsync(profile)`.
   - `ok == false`.
   - `manager.GetSession(profile.Id)` khác `null`.
   - `session.State == ConnectionState.Error`.
   - `await manager.DisposeAsync()` sạch, không treo.

3. **Success path không đổi**:
   - Dùng `ModbusSlaveServer` TCP sẵn có trong test.
   - `ok == true`, `session.State == Connected`.
   - Đọc/ghi một register vẫn hoạt động.

Lưu ý: test phải nhanh và không phụ thuộc mạng ngoài. Dùng port loopback đóng hoặc `TcpListener` mở rồi đóng để chắc chắn refused.

---

## 3. Việc nhỏ, không bắt buộc (chỉ làm nếu không ảnh hưởng phase chính)

1. Ghi rõ trong `README` hoặc `docs/parity-fix-report.md`:
   - Repo poll tham chiếu project driver tại `..\..\..\DBI\src\DBI.Drivers.Modbus`.
   - Cần clone repo `DBI` bên cạnh, hoặc đóng gói driver thành NuGet/submodule.
   - Driver cần tối thiểu commit `6b248a3` và `e66db12`.

2. Cập nhật `docs/parity-fix-report.md` thêm mục ngắn **"Review fixes"**:
   - Recent connections dedup.
   - Initial connect failure surfaced.
   - Test đã thêm và kết quả.

Không thêm alias COM `Mbpoll.*`, không đổi ProgID, không sửa driver trong task này.

---

## 4. Quy tắc bắt buộc

- .NET 8, nullable, async/await, `CancellationToken`.
- Không gọi driver sync trên UI thread.
- Không đổi public behavior ngoài hai lỗi trên.
- Không phá API hiện có; thay đổi phải additive hoặc tương thích compile.
- Không commit `bin/`, `obj/`, log, file rác.
- Commit conventional:
  - `fix(app): deduplicate recent connections`
  - `fix(core): surface initial connection failures`
  - `test(core): cover connection failures and recent list`
  - `docs: record review fixes`
- Không gộp tất cả vào một commit nếu tách được rõ ràng.

---

## 5. Kiểm tra bắt buộc sau khi sửa

```powershell
dotnet build DBI.ModbusPoll.sln -c Debug
dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj --no-build
dotnet build DBI.ModbusPoll.sln -c Release
dotnet test src/DBI.ModbusPoll.Tests/DBI.ModbusPoll.Tests.csproj -c Release --no-build
```

Yêu cầu:

- Build Debug và Release: **0 warning / 0 error**.
- Toàn bộ test cũ **49/49 vẫn pass**, cộng test mới.
- Không regression ở `PhaseOneTests`, `LinkWorkerTests`, `EndToEndSlaveTests`, `AutomationTests`, `DesktopParityTests`.

Nếu môi trường không chạy được test WinForms/COM, ghi rõ test nào bị skip và lý do; không được nói pass khi chưa chạy.

---

## 6. Báo cáo cuối

Trả về đúng cấu trúc:

1. **Files changed** (đường dẫn đầy đủ).
2. **Nguyên nhân gốc** của từng lỗi (1-2 câu).
3. **Cách sửa** (ngắn gọn, kèm tên hàm/API mới).
4. **Commands + kết quả** (build/test Debug và Release).
5. **Test mới** (tên test, kiểm tra gì).
6. **Rủi ro còn lại** (nếu có).
7. **Xác nhận** không còn mục P0 nào bị thay đổi hành vi ngoài phạm vi.

Không tuyên bố "đã đủ parity" nếu ma trận còn Partial; chỉ báo cáo đúng phần đã sửa.
