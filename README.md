# Cổng Quản lý Hoạt động Từ thiện & Quyên góp Trực tuyến

Hệ thống web quản lý chiến dịch từ thiện và tiếp nhận quyên góp trực tuyến (mô hình cơ quan Nhà nước chủ trì phát động, tiếp nhận đóng góp từ Nhân dân và Tập đoàn/Doanh nghiệp), xây dựng bằng **C# / ASP.NET Core 9 MVC + SQL Server**, bám sát nguyên tắc công khai minh bạch của **Nghị định 93/2021/NĐ-CP** và **Thông tư 41/2022/TT-BTC**.

## Tính năng chính

- **Bắt buộc đăng nhập & Phân quyền 4 vai trò (RBAC):**
  - `Donor` (Người dân): Xem chiến dịch, quyên góp VietQR/UNC (có tùy chọn ẩn danh), tra cứu/xuất CSV sao kê công khai, đọc tin Chính phủ, xem lịch sử đóng góp cá nhân.
  - `Staff` (Cán bộ): Quản lý đối tượng thụ hưởng (chống trùng lặp mã định danh), lập phiếu đề xuất giải ngân kèm upload chứng từ, cập nhật tin tức từ trang Chính phủ (`baochinhphu.vn`).
  - `Accountant` (Kế toán): Ghi nhận cam kết Tập đoàn, đối soát xác nhận khoản thu (`Pending` → `Confirmed`), cấp trạng thái chứng từ thuế TNDN cho doanh nghiệp, duyệt giải ngân (có Transaction kiểm tra tồn quỹ & chặn tự duyệt phiếu của chính mình).
  - `Admin` (Quản trị): Toàn quyền quản lý Chiến dịch (tạo/sửa/khóa cổng/xóa nháp), Tài khoản & Phân quyền, và các phân hệ nội bộ.
- **Tra cứu Mã số thuế (MST) doanh nghiệp:** Tự động điền Tên công ty & Địa chỉ doanh nghiệp khi nhập MST hợp lệ (kèm fallback offline để demo).
- **Bảo mật:** PBKDF2 `PasswordHasher`, Cookie Auth `HttpOnly`, global `AutoValidateAntiforgeryToken` (CSRF), `RateLimiter`, kiểm tra magic bytes khi upload chứng từ (`.jpg/.png/.pdf <= 5MB`), ẩn danh phía server.

## Yêu cầu môi trường

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) hoặc SQL Server / SQL Server Express *(nếu dùng bản khác LocalDB, sửa chuỗi kết nối `DefaultConnection` trong `src/CharityWeb/appsettings.json`)*.

## Hướng dẫn cài đặt & chạy dự án

### 1. Khởi tạo cơ sở dữ liệu (SQL Server)
Chạy lần lượt 2 script tại thư mục `database/`:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i database\schema.sql -f 65001
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i database\seed.sql -f 65001
```

*(Hoặc mở `database/schema.sql` rồi `database/seed.sql` trong SQL Server Management Studio và bấm Execute).*

### 2. Chạy Website
```powershell
dotnet run --project src/CharityWeb
```
Mở trình duyệt tại địa chỉ `http://localhost:5063`.

### 3. Chạy kiểm thử tự động (17 tests)
```powershell
dotnet test CharityDonation.sln
```

## Tài khoản Demo (Mật khẩu chung: `123456`)

| Vai trò | Email | Cổng truy cập mặc định |
|---|---|---|
| **Admin** | `admin@thiennguyen.gov.vn` | Cổng Quản trị nội bộ (`/Admin`) |
| **Accountant** | `ketoan@thiennguyen.gov.vn` | Cổng Quản trị nội bộ (`/Admin`) |
| **Staff** | `canbo@nghean.gov.vn` | Cổng Quản trị nội bộ (`/Admin`) |
| **Donor** | `minhanh@gmail.com` | Cổng Người dân (`/`) |

## Chia sẻ cho máy khác xem trong cùng mạng LAN / Wi-Fi

```powershell
dotnet run --project src/CharityWeb --urls "http://0.0.0.0:5063"
```
Máy khác cùng Wi-Fi truy cập qua `http://<IPv4_máy_bạn>:5063` *(mở cổng TCP `5063` trên Windows Firewall nếu cần)*.
