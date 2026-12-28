-- ============================================================================
-- HỆ THỐNG QUẢN LÝ HOẠT ĐỘNG TỪ THIỆN & QUYÊN GÓP TRỰC TUYẾN (CHÍNH PHỦ)
-- RDBMS: Microsoft SQL Server (T-SQL) - Phù hợp C# / ASP.NET Core 9 + EF Core
-- Bám sát Nghị định 93/2021/NĐ-CP & Thông tư 41/2022/TT-BTC
-- ============================================================================

IF DB_ID(N'CharityDonationDB') IS NULL
BEGIN
    CREATE DATABASE CharityDonationDB;
END
GO

USE CharityDonationDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Xóa bảng theo thứ tự phụ thuộc nếu chạy lại script từ đầu
DROP VIEW IF EXISTS dbo.vw_CampaignFinancialSummary;
DROP TABLE IF EXISTS dbo.GovArticles;
DROP TABLE IF EXISTS dbo.HouseholdDisbursements;
DROP TABLE IF EXISTS dbo.Disbursements;
DROP TABLE IF EXISTS dbo.Donations;
DROP TABLE IF EXISTS dbo.Pledges;
DROP TABLE IF EXISTS dbo.Beneficiaries;
DROP TABLE IF EXISTS dbo.Campaigns;
DROP TABLE IF EXISTS dbo.Users;
GO

-- 1. Người dùng & Cán bộ vận hành (Chính phủ / Quản trị / Kế toán / Người dân)
CREATE TABLE dbo.Users (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    FullName      NVARCHAR(150) NOT NULL,
    Email         NVARCHAR(150) NOT NULL UNIQUE,
    PasswordHash  NVARCHAR(255) NOT NULL,
    Role          NVARCHAR(30)  NOT NULL
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Accountant', N'Staff', N'Donor')),
    AgencyName    NVARCHAR(200) NULL, -- VD: Ủy ban TW MTTQ Việt Nam, UBND Tỉnh Nghệ An
    IsActive      BIT           NOT NULL DEFAULT 1,
    CreatedAt     DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
GO

-- 2. Chiến dịch từ thiện (Chỉ cơ quan Nhà nước tạo; mỗi chiến dịch gắn 1 TK riêng)
CREATE TABLE dbo.Campaigns (
    Id                   INT IDENTITY(1,1) PRIMARY KEY,
    Code                 NVARCHAR(20)  NOT NULL UNIQUE, -- Mã ngắn gắn VietQR (VD: CUUTRO26)
    Title                NVARCHAR(250) NOT NULL,
    Category             NVARCHAR(50)  NOT NULL
        CONSTRAINT CK_Campaigns_Category CHECK (Category IN (N'Disaster', N'Medical', N'Education', N'Housing')),
    Description          NVARCHAR(MAX) NOT NULL,
    ImageUrl             NVARCHAR(500) NULL,
    AgencyName           NVARCHAR(200) NOT NULL, -- Cơ quan chủ trì phát động
    NoticeDocUrl         NVARCHAR(500) NULL,     -- Văn bản thông báo phát động theo NĐ 93
    BankCode             NVARCHAR(20)  NOT NULL, -- VD: VCB, BIDV, MB
    BankAccountNo        NVARCHAR(50)  NOT NULL, -- Tài khoản ngân hàng riêng cho chiến dịch
    BankAccountName      NVARCHAR(150) NOT NULL,
    TargetAmount         BIGINT        NOT NULL CONSTRAINT CK_Campaigns_Target CHECK (TargetAmount > 0),
    StartDate            DATETIME2     NOT NULL,
    EndDate              DATETIME2     NOT NULL, -- Hết hạn này hệ thống khóa nhận quyên góp
    DistributionDeadline DATE          NOT NULL, -- Mốc cam kết hoàn thành giải ngân
    Status               NVARCHAR(30)  NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Campaigns_Status CHECK (Status IN (N'Draft', N'Active', N'Closed', N'Completed')),
    CreatedBy            INT           NOT NULL REFERENCES dbo.Users(Id),
    CreatedAt            DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Campaigns_Dates CHECK (EndDate > StartDate)
);
GO

-- 3. Cam kết tài trợ của Tập đoàn / Công ty lớn (ký cam kết trước, chuyển khoản nhiều đợt)
CREATE TABLE dbo.Pledges (
    Id                INT IDENTITY(1,1) PRIMARY KEY,
    CampaignId        INT           NOT NULL REFERENCES dbo.Campaigns(Id),
    CompanyName       NVARCHAR(250) NOT NULL,
    TaxCode           NVARCHAR(20)  NOT NULL, -- Mã số thuế doanh nghiệp
    CompanyAddress    NVARCHAR(350) NULL,     -- Địa chỉ trụ sở theo MST
    ContactEmail      NVARCHAR(150) NULL,
    PledgedAmount     BIGINT        NOT NULL CONSTRAINT CK_Pledges_Amount CHECK (PledgedAmount > 0),
    EarmarkedProvince NVARCHAR(100) NULL,     -- Địa phương chỉ định (nếu có)
    Status            NVARCHAR(30)  NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Pledges_Status CHECK (Status IN (N'Active', N'PartiallyFulfilled', N'Fulfilled', N'Cancelled')),
    CreatedAt         DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
GO

-- 4. Khoản quyên góp thực tế (Từ Người dân & Tập đoàn)
CREATE TABLE dbo.Donations (
    Id                   INT IDENTITY(1,1) PRIMARY KEY,
    CampaignId           INT           NOT NULL REFERENCES dbo.Campaigns(Id),
    PledgeId             INT           NULL REFERENCES dbo.Pledges(Id),
    UserId               INT           NULL REFERENCES dbo.Users(Id), -- NULL nếu khách vãng lai
    DonorType            NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Donations_DonorType CHECK (DonorType IN (N'Individual', N'Corporate')),
    DonorName            NVARCHAR(200) NOT NULL,
    TaxCode              NVARCHAR(20)  NULL, -- Bắt buộc khi DonorType = 'Corporate' để xuất biên bản thuế TNDN
    CompanyAddress       NVARCHAR(350) NULL, -- Địa chỉ doanh nghiệp theo MST
    DonorEmail           NVARCHAR(150) NULL, -- Ẩn khỏi sao kê công khai, dùng gửi biên nhận
    IsAnonymous          BIT           NOT NULL DEFAULT 0,
    Amount               BIGINT        NOT NULL CONSTRAINT CK_Donations_Amount CHECK (Amount > 0),
    PaymentMethod        NVARCHAR(30)  NOT NULL
        CONSTRAINT CK_Donations_Method CHECK (PaymentMethod IN (N'VietQR', N'CorporateUNC', N'Cash')),
    TransferCode         NVARCHAR(50)  NOT NULL UNIQUE, -- VD: CUUTRO26 8F3A12
    BankRefId            NVARCHAR(80)  NULL,            -- Mã giao dịch ngân hàng đối soát
    Status               NVARCHAR(20)  NOT NULL DEFAULT N'Pending'
        CONSTRAINT CK_Donations_Status CHECK (Status IN (N'Pending', N'Confirmed', N'Rejected')),
    TaxCertificateIssued BIT           NOT NULL DEFAULT 0, -- Đã cấp Biên bản xác nhận tài trợ (DN)
    PaidAt               DATETIME2     NULL,
    CreatedAt            DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Donations_CorpTaxCode CHECK (DonorType <> N'Corporate' OR TaxCode IS NOT NULL)
);
GO

-- 5. Đối tượng / Địa phương thụ hưởng (Phòng tránh chi trùng lặp theo NĐ 93)
CREATE TABLE dbo.Beneficiaries (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    BeneficiaryType NVARCHAR(30)  NOT NULL
        CONSTRAINT CK_Beneficiaries_Type CHECK (BeneficiaryType IN (N'LocalAuthority', N'Household')),
    FullNameOrUnit  NVARCHAR(200) NOT NULL,
    Province        NVARCHAR(100) NOT NULL,
    Ward            NVARCHAR(100) NULL,
    HamletOrAddress NVARCHAR(200) NULL, -- Thôn / Xóm / Bản / Địa chỉ chi tiết
    HouseholdSize   INT           NULL CONSTRAINT CK_Beneficiaries_Size CHECK (HouseholdSize IS NULL OR HouseholdSize > 0),
    IdentityCode    NVARCHAR(50)  NULL, -- Mã hộ nghèo hoặc mã đơn vị hành chính (được che khi công khai)
    Notes           NVARCHAR(500) NULL,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
GO

CREATE UNIQUE INDEX UX_Beneficiaries_IdentityCode
    ON dbo.Beneficiaries(IdentityCode)
    WHERE IdentityCode IS NOT NULL;
GO

-- 6. Giải ngân & Chứng từ minh bạch (Người lập chi <> Người duyệt chi)
CREATE TABLE dbo.Disbursements (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    CampaignId     INT           NOT NULL REFERENCES dbo.Campaigns(Id),
    BeneficiaryId  INT           NOT NULL REFERENCES dbo.Beneficiaries(Id),
    Amount         BIGINT        NOT NULL CONSTRAINT CK_Disbursements_Amount CHECK (Amount > 0),
    Purpose        NVARCHAR(500) NOT NULL,
    ProofImageUrl  NVARCHAR(500) NULL, -- Ảnh biên bản bàn giao / hóa đơn có dấu xác nhận
    CreatedBy      INT           NOT NULL REFERENCES dbo.Users(Id),
    ApprovedBy     INT           NULL REFERENCES dbo.Users(Id),
    Status         NVARCHAR(20)  NOT NULL DEFAULT N'Draft'
        CONSTRAINT CK_Disbursements_Status CHECK (Status IN (N'Draft', N'Approved', N'Disbursed', N'Rejected')),
    DisbursedAt    DATETIME2     NULL,
    CreatedAt      DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Disbursements_DualControl CHECK (ApprovedBy IS NULL OR ApprovedBy <> CreatedBy)
);
GO

-- Index phục vụ tra cứu sao kê công khai nhanh
CREATE INDEX IX_Donations_Campaign_Status_PaidAt
    ON dbo.Donations(CampaignId, Status, PaidAt DESC);

CREATE INDEX IX_Disbursements_Campaign_Status
    ON dbo.Disbursements(CampaignId, Status);
GO

-- 6b. Chi tiết giải ngân tới từng Hộ gia đình (Minh bạch từng hộ thuộc 1 đợt giải ngân)
CREATE TABLE dbo.HouseholdDisbursements (
    Id                  INT IDENTITY(1,1) PRIMARY KEY,
    DisbursementId      INT           NOT NULL REFERENCES dbo.Disbursements(Id),
    BeneficiaryId       INT           NOT NULL REFERENCES dbo.Beneficiaries(Id),
    CashAmount          BIGINT        NOT NULL CONSTRAINT CK_HouseholdDisb_Cash CHECK (CashAmount >= 0),
    InKindItem          NVARCHAR(250) NULL,
    InKindValue         BIGINT        NOT NULL DEFAULT 0 CONSTRAINT CK_HouseholdDisb_InKind CHECK (InKindValue >= 0),
    SupportCategory     NVARCHAR(100) NOT NULL,
    DeliveredAt         DATETIME2     NULL,
    ProofPhotoUrl       NVARCHAR(500) NULL,
    IsConfirmedReceived BIT           NOT NULL DEFAULT 1,
    CreatedAt           DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_HouseholdDisb_HasValue CHECK (CashAmount > 0 OR InKindValue > 0),
    CONSTRAINT UQ_HouseholdDisb_Disb_Ben UNIQUE (DisbursementId, BeneficiaryId)
);
GO

CREATE INDEX IX_HouseholdDisbursements_BeneficiaryId
    ON dbo.HouseholdDisbursements(BeneficiaryId);
GO

-- 7. Tin tức & Thông báo chính thức từ Cổng TTĐT / Báo Điện tử Chính phủ
CREATE TABLE dbo.GovArticles (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Title       NVARCHAR(350) NOT NULL,
    Summary     NVARCHAR(800) NULL,
    ImageUrl    NVARCHAR(500) NULL,
    SourceName  NVARCHAR(150) NOT NULL DEFAULT N'Báo Điện tử Chính phủ (baochinhphu.vn)',
    SourceUrl   NVARCHAR(700) NOT NULL UNIQUE,
    Category    NVARCHAR(50)  NOT NULL DEFAULT N'Chính sách & An sinh',
    PublishedAt DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    FetchedAt   DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
GO

-- 8. View tổng hợp tài chính công khai theo từng chiến dịch (Thu - Chi = Tồn quỹ)
CREATE VIEW dbo.vw_CampaignFinancialSummary AS
SELECT
    c.Id,
    c.Code,
    c.Title,
    c.AgencyName,
    c.TargetAmount,
    c.StartDate,
    c.EndDate,
    c.Status,
    ISNULL(d.TotalConfirmedDonations, 0) AS TotalConfirmedDonations,
    ISNULL(d.ConfirmedDonationCount, 0)  AS ConfirmedDonationCount,
    ISNULL(p.TotalPledgedAmount, 0)      AS TotalPledgedAmount,
    ISNULL(b.TotalDisbursedAmount, 0)    AS TotalDisbursedAmount,
    ISNULL(d.TotalConfirmedDonations, 0) - ISNULL(b.TotalDisbursedAmount, 0) AS RemainingBalance
FROM dbo.Campaigns c
OUTER APPLY (
    SELECT
        SUM(CASE WHEN Status = N'Confirmed' THEN Amount ELSE 0 END) AS TotalConfirmedDonations,
        SUM(CASE WHEN Status = N'Confirmed' THEN 1 ELSE 0 END)      AS ConfirmedDonationCount
    FROM dbo.Donations
    WHERE CampaignId = c.Id
) d
OUTER APPLY (
    SELECT SUM(PledgedAmount) AS TotalPledgedAmount
    FROM dbo.Pledges
    WHERE CampaignId = c.Id AND Status <> N'Cancelled'
) p
OUTER APPLY (
    SELECT SUM(Amount) AS TotalDisbursedAmount
    FROM dbo.Disbursements
    WHERE CampaignId = c.Id AND Status = N'Disbursed'
) b;
GO
