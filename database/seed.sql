-- ============================================================================
-- DỮ LIỆU MẪU (SEED DATA) ĐỂ DEMO & CHẤM BÀI
-- Chạy sau schema.sql
-- ============================================================================

USE CharityDonationDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Tài khoản cán bộ vận hành (Mật khẩu mẫu: hashed placeholder để test)
INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, AgencyName)
VALUES
    (N'Nguyễn Quản Trị', N'admin@thiennguyen.gov.vn',   N'HASH_DEMO_ADMIN', N'Admin',      N'Ủy ban TW MTTQ Việt Nam'),
    (N'Trần Kế Toán',    N'ketoan@thiennguyen.gov.vn',  N'HASH_DEMO_ACC',   N'Accountant', N'Ban Cứu trợ Trung ương'),
    (N'Lê Cán Bộ',       N'canbo@nghean.gov.vn',        N'HASH_DEMO_STAFF', N'Staff',      N'UBND Tỉnh Nghệ An'),
    (N'Phạm Minh Anh',   N'minhanh@gmail.com',          N'HASH_DEMO_DONOR', N'Donor',      NULL);
GO

DECLARE @AdminId INT      = (SELECT Id FROM dbo.Users WHERE Email = N'admin@thiennguyen.gov.vn');
DECLARE @AccountantId INT = (SELECT Id FROM dbo.Users WHERE Email = N'ketoan@thiennguyen.gov.vn');
DECLARE @StaffId INT      = (SELECT Id FROM dbo.Users WHERE Email = N'canbo@nghean.gov.vn');
DECLARE @DonorUserId INT  = (SELECT Id FROM dbo.Users WHERE Email = N'minhanh@gmail.com');

-- 2. Chiến dịch từ thiện của Chính phủ
INSERT INTO dbo.Campaigns
    (Code, Title, Category, Description, AgencyName, BankCode, BankAccountNo, BankAccountName, TargetAmount, StartDate, EndDate, DistributionDeadline, Status, CreatedBy)
VALUES
    (N'CUUTRO26',
     N'Cứu trợ khẩn cấp đồng bào vùng lũ Nghệ An 2026',
     N'Disaster',
     N'Vận động hỗ trợ lương thực, nước sạch và sửa chữa nhà cửa cho các hộ dân bị ảnh hưởng mưa lũ tại Nghệ An.',
     N'Ủy ban TW MTTQ Việt Nam',
     N'VCB', N'999900001111', N'BAN CUU TRO TRUNG UONG',
     5000000000, '2026-11-01', '2026-12-31', '2027-01-15', N'Active', @AdminId),

    (N'XNT2026',
     N'Chương trình Chung tay xóa nhà tạm, nhà dột nát 2026',
     N'Housing',
     N'Huy động nguồn lực xây mới nhà đại đoàn kết cho hộ nghèo các tỉnh miền núi phía Bắc.',
     N'Ủy ban TW MTTQ Việt Nam',
     N'BIDV', N'123456789000', N'QUY VI NGUOI NGHEO TW',
     20000000000, '2026-10-01', '2026-12-31', '2027-03-31', N'Active', @AdminId);

DECLARE @CmpCuuTro INT = (SELECT Id FROM dbo.Campaigns WHERE Code = N'CUUTRO26');
DECLARE @CmpXNT INT    = (SELECT Id FROM dbo.Campaigns WHERE Code = N'XNT2026');

-- 3. Cam kết tài trợ từ Tập đoàn lớn
INSERT INTO dbo.Pledges (CampaignId, CompanyName, TaxCode, CompanyAddress, ContactEmail, PledgedAmount, EarmarkedProvince, Status)
VALUES
    (@CmpXNT, N'Tập đoàn Công nghiệp Viễn thông ABC', N'0100123456', N'Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội', N'esg@abc-corp.vn', 2000000000, N'Nghệ An', N'PartiallyFulfilled');

DECLARE @PledgeAbc INT = SCOPE_IDENTITY();

-- 4. Các khoản quyên góp (Cả Tập đoàn & Người dân, có ẩn danh và công khai)
INSERT INTO dbo.Donations
    (CampaignId, PledgeId, UserId, DonorType, DonorName, TaxCode, CompanyAddress, DonorEmail, IsAnonymous, Amount, PaymentMethod, TransferCode, BankRefId, Status, TaxCertificateIssued, PaidAt)
VALUES
    -- Tập đoàn ABC chuyển đợt 1 (1 tỷ / 2 tỷ cam kết)
    (@CmpXNT, @PledgeAbc, NULL, N'Corporate', N'Tập đoàn Công nghiệp Viễn thông ABC', N'0100123456', N'Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội', N'esg@abc-corp.vn', 0,
     1000000000, N'CorporateUNC', N'XNT2026 DN0100123456 D1', N'FT26320998811', N'Confirmed', 1, '2026-11-10 09:30:00'),

    -- Người dân công khai tên qua VietQR
    (@CmpCuuTro, NULL, @DonorUserId, N'Individual', N'Phạm Minh Anh', NULL, NULL, N'minhanh@gmail.com', 0,
     500000, N'VietQR', N'CUUTRO26 7A91C2', N'FT26321001122', N'Confirmed', 0, '2026-11-15 14:20:00'),

    -- Người dân chọn ẩn danh qua VietQR
    (@CmpCuuTro, NULL, NULL, N'Individual', N'Nguyễn Văn Bảo', NULL, NULL, NULL, 1,
     200000, N'VietQR', N'CUUTRO26 3D88F1', N'FT26321004455', N'Confirmed', 0, '2026-11-16 08:05:00'),

    -- Giao dịch đang chờ xác nhận (dùng test nút Giả lập ngân hàng báo có)
    (@CmpCuuTro, NULL, NULL, N'Individual', N'Trần Quốc Cường', NULL, NULL, N'cuong@gmail.com', 0,
     1000000, N'VietQR', N'CUUTRO26 9E12B4', NULL, N'Pending', 0, NULL);

-- 5. Đối tượng / Địa phương thụ hưởng
INSERT INTO dbo.Beneficiaries (BeneficiaryType, FullNameOrUnit, Province, Ward, IdentityCode, Notes)
VALUES
    (N'LocalAuthority', N'UBND Xã Mường Xén', N'Nghệ An', N'Xã Mường Xén', N'NA-KYSON-MX', N'Tiếp nhận nhu yếu phẩm đợt 1 cho 50 hộ'),
    (N'Household',      N'Hộ ông Lô Văn Hợi',  N'Nghệ An', N'Xã Tà Cạ',     N'HN-NA-00421', N'Hộ nghèo bị sập nhà do lũ');

DECLARE @BenXa INT = (SELECT Id FROM dbo.Beneficiaries WHERE IdentityCode = N'NA-KYSON-MX');
DECLARE @BenHo INT = (SELECT Id FROM dbo.Beneficiaries WHERE IdentityCode = N'HN-NA-00421');

-- 6. Đợt giải ngân (Staff tạo, Accountant duyệt -> đảm bảo CreatedBy <> ApprovedBy)
INSERT INTO dbo.Disbursements
    (CampaignId, BeneficiaryId, Amount, Purpose, ProofImageUrl, CreatedBy, ApprovedBy, Status, DisbursedAt)
VALUES
    (@CmpCuuTro, @BenXa, 300000, N'Mua nước sạch và lương khô đợt 1 trao cho UBND Xã Mường Xén', N'/uploads/proofs/bien-ban-muong-xen.jpg', @StaffId, @AccountantId, N'Disbursed', '2026-11-18 16:00:00'),
    (@CmpXNT,    @BenHo, 50000000, N'Hỗ trợ xây mới 01 căn nhà đại đoàn kết tại Xã Tà Cạ', N'/uploads/proofs/nha-dai-doan-ket-01.jpg', @StaffId, @AccountantId, N'Disbursed', '2026-11-20 10:15:00');
GO

-- 7. Bài báo mẫu từ Cổng TTĐT Chính phủ / Báo Điện tử Chính phủ
INSERT INTO dbo.GovArticles (Title, Summary, ImageUrl, SourceName, SourceUrl, Category, PublishedAt)
VALUES
    (N'Triển khai Nghị định 93/2021/NĐ-CP: Minh bạch tài khoản riêng và sao kê vận động từ thiện',
     N'Quy định bắt buộc công khai mục đích, phạm vi, tài khoản tiếp nhận riêng biệt, dừng tiếp nhận khi hết hạn cam kết và công bố kết quả thu – chi rõ ràng.',
     N'/images/news/news-law.svg',
     N'Cổng TTĐT Chính phủ (chinhphu.vn)',
     N'https://chinhphu.vn/van-ban-nghi-dinh-93-2021-nd-cp',
     N'Pháp lý minh bạch',
     '2026-11-20 09:00:00'),

    (N'Đẩy nhanh tiến độ Chương trình xóa nhà tạm, nhà dột nát trên phạm vi cả nước',
     N'Huy động nguồn lực từ ngân sách Nhà nước kết hợp đóng góp tự nguyện của Nhân dân và cộng đồng doanh nghiệp, bảo đảm đúng đối tượng hộ nghèo, cận nghèo.',
     N'/images/news/news-housing.svg',
     N'Báo Điện tử Chính phủ (baochinhphu.vn)',
     N'https://baochinhphu.vn/xoa-nha-tam-nha-dot-nat-2026',
     N'An sinh xã hội',
     '2026-11-25 14:30:00'),

    (N'Hướng dẫn doanh nghiệp lập hồ sơ tài trợ khắc phục thiên tai được trừ thuế TNDN',
     N'Doanh nghiệp tài trợ thông qua cơ quan, tổ chức có chức năng huy động hợp pháp cần lưu giữ biên bản xác nhận tài trợ, chứng từ chuyển khoản và danh sách thụ hưởng.',
     N'/images/news/news-tax.svg',
     N'Báo Điện tử Chính phủ (baochinhphu.vn)',
     N'https://baochinhphu.vn/huong-dan-ho-so-tai-tro-thien-tai-thue-tndn',
     N'Chính sách Doanh nghiệp',
     '2026-11-28 08:15:00');
GO

-- Kiểm tra nhanh kết quả tổng hợp sao kê
SELECT * FROM dbo.vw_CampaignFinancialSummary;
GO
