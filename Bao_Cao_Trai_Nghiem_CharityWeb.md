# BÁO CÁO TRẢI NGHIỆM
**Môn học:** Phát triển và Bảo trì phần mềm  

---

## Thông tin chung

| Hạng mục | Nội dung thực tế |
|---|---|
| **Tên đề tài / Hệ thống** | **Cổng Quản lý Hoạt động Từ thiện & Quyên góp Trực tuyến** (`CharityWeb`) |
| **Thành viên nhóm** | `[Họ và tên] – MSV: [Mã sinh viên] – Vai trò: Phân tích, Thiết kế, Lập trình Full-stack, Kiểm thử & Triển khai` |
| **Tài nguyên dự án** | - **GitHub:** https://github.com/NuclearLoli/Web-quy-n-g-p-t-thi-n<br>- **Bản Demo (EXP Cloud):** `[Điền tên miền demo của bạn, VD: http://<ten-mien>:80]`<br>- **Quản lý công việc:** Quản lý theo các mốc Checkpoint & lịch sử Commit trên GitHub |

---

## 1. Phân tích và Thiết kế

### 1.1. Mô tả bài toán
Hoạt động quyên góp từ thiện trực tuyến thường gặp vấn đề thiếu minh bạch dòng tiền, khó đối soát giữa tiền cam kết của doanh nghiệp và tiền thực nhận, cũng như chưa công khai chi tiết khoản hỗ trợ đến từng hộ gia đình thụ hưởng. Hệ thống **Cổng Quản lý Hoạt động Từ thiện & Quyên góp Trực tuyến** được xây dựng theo mô hình cơ quan Nhà nước chủ trì phát động chiến dịch, tiếp nhận đóng góp tự nguyện từ Nhân dân và Tập đoàn/Doanh nghiệp, bám sát **Nghị định 93/2021/NĐ-CP** và **Thông tư 41/2022/TT-BTC**. Hệ thống phục vụ 4 nhóm đối tượng: **Người dân / Doanh nghiệp (`Donor`)**, **Cán bộ địa phương (`Staff`)**, **Kế toán (`Accountant`)** và **Quản trị viên (`Admin`)**.

### 1.2. Danh sách chức năng chính (đã xây dựng thực tế)
- **Public Dashboard & Cổng thông tin công khai (không cần đăng nhập):**
  - Xem 4 chỉ số tổng quan (Tổng thực thu, Cam kết Tập đoàn, Đã giải ngân, Số hộ gia đình đã hỗ trợ).
  - Xem danh sách chiến dịch, lọc theo lĩnh vực/trạng thái, xem chi tiết tiến độ và tài khoản tiếp nhận riêng.
  - Đọc và tìm kiếm bài báo từ Cổng TTĐT / Báo Điện tử Chính phủ (`baochinhphu.vn`, `chinhphu.vn`).
  - Tra cứu **Sao kê Thu–Chi** và **Sao kê chi tiết từng Hộ gia đình** (có che 1 phần mã định danh), xem lịch sử nhận hỗ trợ của từng hộ và xuất file CSV.
- **Quyên góp trực tuyến (yêu cầu đăng nhập):**
  - Hỗ trợ **Cá nhân** (tùy chọn ẩn danh) và **Doanh nghiệp/Tập đoàn** (nhập Mã số thuế tự động tra cứu & điền Tên công ty, Địa chỉ qua `TaxLookupService`).
  - Tự động sinh mã giao dịch (`TransferCode`) và mã **VietQR động**; khóa nhận quyên góp khi chiến dịch hết hạn (`EndDate`).
  - Xem lịch sử quyên góp cá nhân (`/Account/MyDonations`).
- **Cổng Quản trị Nội bộ (`/Admin` — phân quyền RBAC):**
  - `Admin`: Tạo/sửa/khóa/xóa nháp chiến dịch; quản lý tài khoản & phân quyền; xóa hồ sơ/bài viết.
  - `Accountant`: Ghi nhận cam kết Tập đoàn; đối soát xác nhận khoản thu (`Pending` → `Confirmed`); cấp trạng thái chứng từ thuế TNDN; duyệt/từ chối phiếu giải ngân (có Transaction kiểm tra tồn quỹ và chặn tự duyệt phiếu mình lập).
  - `Staff`: Quản lý đối tượng thụ hưởng (chống trùng mã định danh); lập phiếu đề xuất giải ngân kèm upload chứng từ; thêm từng hộ lẻ hoặc import hàng loạt CSV phân bổ hộ gia đình; đồng bộ bài báo từ nguồn Chính phủ.

### 1.3. Kiến trúc & Công nghệ sử dụng
- **Kiến trúc:** ASP.NET Core MVC phân tầng (`Models` – `Data/DbContext` – `Services` – `Controllers` – `Views`) kết hợp `Areas/Admin` tách biệt Cổng Người dân và Cổng Quản trị Nội bộ.
- **Backend:** C# / **ASP.NET Core 9.0**, **Entity Framework Core 9** (ORM), Cookie Authentication, PBKDF2 `PasswordHasher`, `RateLimiter`, `ResponseCompression`.
- **Frontend:** Razor Views, HTML5/CSS3, **Bootstrap 5**, JavaScript thuần (tra cứu MST, chọn nhanh mức tiền, sao chép mã VietQR).
- **Database:** **Microsoft SQL Server** (`LocalDB` khi phát triển trên Windows, **SQL Server 2022 Docker** khi triển khai trên Ubuntu).
- **Kiểm thử:** **xUnit** + `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory<Program>`).

### 1.4. Thiết kế thực tế của dự án

#### a) Sơ đồ luồng nghiệp vụ chính (Use Case)
```mermaid
flowchart LR
    Guest["Khách / Người dân"] --> Public["Public Dashboard, Chiến dịch, Tin Chính phủ, Sao kê Hộ dân"]
    Donor["Người dân / Doanh nghiệp (Đã đăng nhập)"] --> Donate["Quyên góp VietQR / UNC + Tra cứu MST"]
    Staff["Cán bộ (Staff)"] --> Ben["Quản lý Hộ thụ hưởng & Lập phiếu chi (Draft) + Chia hộ / Import CSV"]
    Accountant["Kế toán (Accountant)"] --> Confirm["Xác nhận Thu (Confirmed) & Duyệt Chi (Disbursed)"]
    Admin["Quản trị (Admin)"] --> Manage["Quản lý Chiến dịch, Tài khoản & Toàn hệ thống"]
```

#### b) Sơ đồ Cơ sở dữ liệu (ERD thực tế từ `database/schema.sql`)
```mermaid
erDiagram
    USERS ||--o{ CAMPAIGNS : "CreatedBy"
    USERS ||--o{ DONATIONS : "UserId"
    USERS ||--o{ DISBURSEMENTS : "CreatedBy / ApprovedBy"
    CAMPAIGNS ||--o{ PLEDGES : "CampaignId"
    CAMPAIGNS ||--o{ DONATIONS : "CampaignId"
    PLEDGES ||--o{ DONATIONS : "PledgeId"
    CAMPAIGNS ||--o{ DISBURSEMENTS : "CampaignId"
    BENEFICIARIES ||--o{ DISBURSEMENTS : "BeneficiaryId"
    DISBURSEMENTS ||--o{ HOUSEHOLD_DISBURSEMENTS : "DisbursementId"
    BENEFICIARIES ||--o{ HOUSEHOLD_DISBURSEMENTS : "BeneficiaryId"
```
*(Hệ thống gồm 8 bảng: `Users`, `Campaigns`, `Pledges`, `Donations`, `Beneficiaries`, `Disbursements`, `HouseholdDisbursements`, `GovArticles` và 1 View tổng hợp `vw_CampaignFinancialSummary`).*

#### c) Ảnh chụp giao diện cốt lõi
- `[Chèn ảnh 1: Public Dashboard trang chủ (/)]`
- `[Chèn ảnh 2: Màn hình Quyên góp VietQR & Tra cứu Mã số thuế (/Donate/Create)]`
- `[Chèn ảnh 3: Màn hình Sao kê chi tiết từng Hộ gia đình (/Statement/Households)]`

---

## 2. Phát triển hệ thống

### 2.1. Phân công công việc
| Thành viên | Module / Tính năng phụ trách | Tiến độ |
|---|---|---|
| `[Họ tên – MSV]` | Thiết kế DB (`schema.sql`, `seed.sql`), Backend ASP.NET Core 9, Bảo mật & RBAC, Frontend giao diện, Kiểm thử tự động (19 tests) & Deploy VPS | Hoàn thành 100% |

`[Chèn ảnh: Bảng quản lý tiến độ / GitHub commits nếu có]`

### 2.2. Quy trình làm việc với mã nguồn
- **Tổ chức thư mục:**
  - `database/`: `schema.sql`, `seed.sql`
  - `src/CharityWeb/`: Mã nguồn chính (`Controllers/`, `Areas/Admin/`, `Models/`, `Data/`, `Services/`, `Views/`, `wwwroot/`)
  - `tests/CharityWeb.Tests/`: Dự án kiểm thử tích hợp (`CharityWebFactory.cs`, `SecurityAndBusinessTests.cs`)
- **Quy ước Git:** Sử dụng nhánh `main` làm nhánh chính ổn định, loại bỏ các tệp build/runtime (`bin/`, `obj/`, `wwwroot/uploads/`) qua `.gitignore`.

`[Chèn ảnh: Lịch sử Commit trên GitHub (git log --oneline hoặc giao diện GitHub)]`

### 2.3. Sản phẩm hoàn thiện
- `[Chèn ảnh: Trang Đăng nhập (/Account/Login) – Đầu vào: Email/Mật khẩu → Đầu ra: Cookie phân quyền chuyển đúng cổng]`
- `[Chèn ảnh: Trang Quản trị Nội bộ (/Admin/Dashboard) – Đầu vào: Tài khoản Admin/Accountant/Staff → Đầu ra: Sidebar & số liệu theo quyền]`
- `[Chèn ảnh: Chi tiết Đợt giải ngân & Phân bổ hộ (/Admin/Disbursements/Details/1) – Đầu vào: Hộ lẻ hoặc file CSV → Đầu ra: Danh sách hộ hợp lệ không vượt tồn quỹ]`

---

## 3. Kiểm thử (Test)

### 3.1. Danh sách Test Case thực tế (trích từ `tests/CharityWeb.Tests/SecurityAndBusinessTests.cs`)

| Mã TC | Chức năng | Dữ liệu thử | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|
| `TC01` | Public Dashboard | Truy cập `/`, `/News`, `/Statement/Households` chưa đăng nhập | Trả về `200 OK`, hiển thị số liệu & bài báo | Trả về `200 OK`, hiển thị đúng | **Pass** |
| `TC02` | Bắt buộc đăng nhập khi quyên góp | Truy cập `/Donate/Create?campaignId=1` chưa đăng nhập | Chuyển hướng (`302`) sang `/Account/Login` | Chuyển hướng đúng sang Login | **Pass** |
| `TC03` | Phân quyền RBAC (`Donor`, `Staff`) | `Donor` vào `/Admin/Campaigns`; `Staff` POST `Approve` | Bị chặn chuyển sang `/Account/AccessDenied` | Bị chặn đúng (`AccessDenied`) | **Pass** |
| `TC04` | Chống CSRF | Gửi `POST /Account/Login` thiếu `__RequestVerificationToken` | Trả về `400 BadRequest` | Trả về `400 BadRequest` | **Pass** |
| `TC05` | Ẩn danh & Che mã định danh | Xem `/Statement` và `/Statement/Households` | Hiện `"Nhà hảo tâm ẩn danh"`, mã `HN-NA-00421` che thành `******0421` | Che đúng hoàn toàn | **Pass** |
| `TC06` | Khóa chiến dịch hết hạn | Tạo donation cho chiến dịch có `EndDate` quá khứ | Từ chối tạo giao dịch, báo hết hạn | Từ chối đúng | **Pass** |
| `TC07` | Kiểm soát chéo & Chống âm quỹ | `Accountant` tự duyệt phiếu mình lập; hoặc chi `999.999.999 đ` | Từ chối duyệt chi (`kiểm soát chéo` / `không đủ tồn quỹ`) | Từ chối đúng | **Pass** |
| `TC08` | Phân bổ hộ & Import CSV | Thêm hộ vượt tổng phiếu chi; thêm trùng hộ; import CSV 2 hộ | Chặn vượt tiền/trùng hộ; import CSV thành công 2 hộ | Đạt đúng mong đợi | **Pass** |
| `TC09` | Tra cứu Mã số thuế | Gọi `/Donate/LookupTaxCode?taxCode=0100109106` và `../../etc/passwd` | `0100109106` trả tên & địa chỉ; payload lỗi trả `found: false` | Đạt đúng mong đợi | **Pass** |
| `TC10` | Chống XSS, SQLi & Upload giả | Nhập `<script>alert('XSS')</script>`, `' OR 1=1 --`, file `.jpg` chứa header `MZ` | HTML-encode chuỗi XSS, tìm kiếm an toàn, từ chối file giả | Đạt đúng mong đợi | **Pass** |

### 3.2. Nhật ký lỗi (Bug Log)
1. **Lỗi mã hóa ký tự tiếng Việt trên HTML (`HtmlEncoder`):**
   - *Mô tả:* Khi render chữ tiếng Việt có dấu ra HTML, chuỗi bị chuyển thành mã `&#x...;` làm kiểm thử và tìm kiếm chuỗi không khớp.
   - *Nguyên nhân:* `HtmlEncoder` mặc định của ASP.NET Core chỉ cho phép dải `BasicLatin`.
   - *Cách sửa:* Đăng ký `HtmlEncoder.Create(...)` bổ sung `Latin1Supplement`, `LatinExtendedA/B`, `LatinExtendedAdditional` trong `Program.cs`.
2. **Lỗi `LocalDB is not supported on this platform` khi deploy lên Ubuntu:**
   - *Mô tả:* Ứng dụng crash khi khởi động trên VPS Ubuntu.
   - *Nguyên nhân:* Chuỗi kết nối mặc định trỏ vào `(localdb)\MSSQLLocalDB` vốn chỉ chạy trên Windows.
   - *Cách sửa:* Chạy SQL Server 2022 bằng Docker trên Ubuntu và truyền chuỗi kết nối qua biến môi trường `ConnectionStrings__DefaultConnection`.

### 3.3. Kiểm thử bổ sung
- Toàn bộ **19/19 Integration & Unit Tests** trong `CharityWeb.Tests` chạy bằng `dotnet test CharityDonation.sln` đều **Pass (100%)**.
- `[Chèn ảnh: Kết quả chạy lệnh dotnet test]`

---

## 4. Setup, Vận hành và Bảo trì hệ thống

### 4.1. Hướng dẫn cài đặt (Setup trên máy cá nhân Windows)
1. **Yêu cầu:** .NET 9 SDK, SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) và `sqlcmd`.
2. **Tải mã nguồn & Nạp CSDL:**
   ```bat
   git clone https://github.com/NuclearLoli/Web-quy-n-g-p-t-thi-n.git
   cd Web-quy-n-g-p-t-thi-n
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i database\schema.sql -f 65001
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i database\seed.sql -f 65001
   ```
3. **Chạy ứng dụng & Kiểm thử:**
   ```bat
   dotnet test CharityDonation.sln
   dotnet run --project src\CharityWeb
   ```
   Truy cập `http://localhost:5063`.

### 4.2. Triển khai và Vận hành (VPS Ubuntu trên EXP Cloud)
- **Môi trường:** Máy ảo Ubuntu 24.04 (2 vCPU, 4 GB RAM), cài `.NET 9 SDK` (qua `ppa:dotnet/backports`) và **SQL Server 2022** chạy trong Docker container (`sqlserver`, port `1433`).
- **Lệnh chạy ứng dụng:**
  ```bash
  sudo nohup env ConnectionStrings__DefaultConnection="Server=localhost,1433;Database=CharityDonationDB;User Id=sa;Password=Charity@2026Strong;TrustServerCertificate=True;" \
    dotnet run --project src/CharityWeb -c Release --urls "http://0.0.0.0:80" > app.log 2>&1 &
  ```
- **Xem log sự cố:** `tail -n 50 app.log` hoặc `sudo docker logs sqlserver`.
- **Phương án sao lưu (Backup) dữ liệu:** Định kỳ xuất file `.bak` từ container SQL Server bằng `sqlcmd` (`BACKUP DATABASE CharityDonationDB TO DISK = '/var/opt/mssql/backup/charity.bak'`) và copy ra ngoài bằng `docker cp`.

### 4.3. Trải nghiệm bảo trì
- **Tình huống thực tế đã xử lý:** Sau khi hoàn thành phiên bản đầu (yêu cầu đăng nhập toàn trang), hệ thống được yêu cầu mở rộng thêm **Public Dashboard** cho khách vãng lai xem thông tin & bài báo không cần đăng nhập, đồng thời bổ sung **Sao kê chi tiết từng hộ gia đình** (hỗ trợ cả nhập lẻ và import CSV). Nhờ cấu trúc tách biệt `Services` (`CharityService`) và `ViewModels`, việc nâng cấp chỉ cần thêm bảng `HouseholdDisbursements`, mở `FallbackPolicy` và giữ nguyên toàn bộ luồng nghiệp vụ cũ.
- **Tự đánh giá khả năng bảo trì:** Mã nguồn phân tách rõ ràng theo MVC + Services, dễ đọc và dễ mở rộng. Điểm cần cải thiện trong tương lai là tích hợp Webhook ngân hàng thật để tự động đối soát `Pending` → `Confirmed` và bổ sung chức năng xuất PDF Biên bản xác nhận tài trợ (Mẫu 01/TNDN).
