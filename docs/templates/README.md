# Template profile thiết bị DBI

Thư mục này chứa mẫu để tạo **device profile** cho DBI Modbus Poll.

## Tệp

| Tệp | Mục đích |
|---|---|
| `dbi-device-profile.example.json` | Ví dụ đầy đủ schema profile: thông tin thiết bị, defaults, register map, enum, bitset, quyền ghi, min/max, tag critical |
| `register-map.example.csv` | Ví dụ register map dạng CSV để nhập nhanh hoặc chuyển thành JSON |

## Quy ước chính

- `address` luôn là **địa chỉ protocol base 0** (địa chỉ thực gửi trên đường truyền).
- `function`: 1 = Coils, 2 = Discrete Inputs, 3 = Holding Registers, 4 = Input Registers.
- `type`: `int16`, `uint16`, `int32`, `uint32`, `int64`, `uint64`, `float32`, `float64`, `bit`, `bitset`.
- `access`: `R` (chỉ đọc), `W` (chỉ ghi), `RW` (đọc/ghi).
- `critical: true` — tag nguy hiểm, cần xác nhận đặc biệt trước khi ghi.
- `wordOrder`/`byteOrder` trong `defaults` áp dụng cho các register nhiều word nếu register không override.
- Với `float32`/`float64`, cần xác định đúng thứ tự word/byte của thiết bị (AB CD, CD AB, BA DC, DC BA).

## Cách dùng

1. Sao chép file JSON mẫu, đổi `profileId`, `name`, `vendor`.
2. Thay `registers` bằng register map thực tế của dòng thiết bị DBI.
3. Validate JSON (schema sẽ được cung cấp khi triển khai).
4. Import vào DBI Modbus Poll qua **Tools → Device Profiles → Import**.
5. Tạo block từ profile: chọn profile, chọn nhóm register, app tự điền địa chỉ/format/đơn vị.

> **Lưu ý:** Register map trong ví dụ là dữ liệu giả định, không phải register map chính thức của thiết bị DBI nào.
