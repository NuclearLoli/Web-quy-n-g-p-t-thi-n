using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CharityWeb.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Accountant = "Accountant";
    public const string Staff = "Staff";
    public const string Donor = "Donor";
}

public class User
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string Role { get; set; } = Roles.Donor;

    [StringLength(200)]
    public string? AgencyName { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Campaign
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã chiến dịch")]
    [RegularExpression(@"^[A-Za-z0-9_-]{3,20}$", ErrorMessage = "Mã chỉ gồm chữ, số, '-' hoặc '_' (3-20 ký tự)")]
    [StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tiêu đề chiến dịch")]
    [StringLength(250)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Category { get; set; } = "Disaster";

    [Required(ErrorMessage = "Vui lòng nhập mô tả")]
    public string Description { get; set; } = string.Empty;

    [StringLength(500)]
    public string? ImageUrl { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập cơ quan chủ trì")]
    [StringLength(200)]
    public string AgencyName { get; set; } = "Ủy ban TW MTTQ Việt Nam";

    [StringLength(500)]
    public string? NoticeDocUrl { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã ngân hàng")]
    [StringLength(20)]
    public string BankCode { get; set; } = "VCB";

    [Required(ErrorMessage = "Vui lòng nhập số tài khoản")]
    [StringLength(50)]
    public string BankAccountNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên chủ tài khoản")]
    [StringLength(150)]
    public string BankAccountName { get; set; } = string.Empty;

    [Range(1_000_000, 10_000_000_000_000, ErrorMessage = "Mục tiêu tối thiểu 1.000.000 VNĐ")]
    public long TargetAmount { get; set; }

    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(1);
    public DateOnly DistributionDeadline { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddMonths(2));

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public User? Creator { get; set; }
    public ICollection<Donation> Donations { get; set; } = [];
    public ICollection<Pledge> Pledges { get; set; } = [];
    public ICollection<Disbursement> Disbursements { get; set; } = [];

    [NotMapped]
    public bool IsAcceptingDonations =>
        Status == "Active" && DateTime.Now >= StartDate && DateTime.Now <= EndDate;
}

public class GovArticle
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tiêu đề bài báo")]
    [StringLength(350)]
    public string Title { get; set; } = string.Empty;

    [StringLength(800)]
    public string? Summary { get; set; }

    [StringLength(500)]
    public string? ImageUrl { get; set; }

    [Required]
    [StringLength(150)]
    public string SourceName { get; set; } = "Báo Điện tử Chính phủ (baochinhphu.vn)";

    [Required(ErrorMessage = "Vui lòng nhập đường dẫn bài viết")]
    [Url(ErrorMessage = "Đường dẫn bài viết không hợp lệ")]
    [StringLength(700)]
    public string SourceUrl { get; set; } = string.Empty;

    [StringLength(50)]
    public string Category { get; set; } = "Chính sách & An sinh";

    public DateTime PublishedAt { get; set; } = DateTime.Now;
    public DateTime FetchedAt { get; set; } = DateTime.Now;
}

public class Pledge
{
    public int Id { get; set; }
    public int CampaignId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên tập đoàn / công ty")]
    [StringLength(250)]
    public string CompanyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã số thuế")]
    [RegularExpression(@"^[0-9-]{10,14}$", ErrorMessage = "Mã số thuế gồm 10-14 ký tự số")]
    [StringLength(20)]
    public string TaxCode { get; set; } = string.Empty;

    [StringLength(350)]
    public string? CompanyAddress { get; set; }

    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(150)]
    public string? ContactEmail { get; set; }

    [Range(1_000_000, 10_000_000_000_000, ErrorMessage = "Số tiền cam kết tối thiểu 1.000.000 VNĐ")]
    public long PledgedAmount { get; set; }

    [StringLength(100)]
    public string? EarmarkedProvince { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Campaign? Campaign { get; set; }
    public ICollection<Donation> Donations { get; set; } = [];
}

public class Donation
{
    public int Id { get; set; }
    public int CampaignId { get; set; }
    public int? PledgeId { get; set; }
    public int? UserId { get; set; }

    [Required]
    [StringLength(20)]
    public string DonorType { get; set; } = "Individual";

    [Required(ErrorMessage = "Vui lòng nhập tên người/đơn vị ủng hộ")]
    [StringLength(200)]
    public string DonorName { get; set; } = string.Empty;

    [StringLength(20)]
    public string? TaxCode { get; set; }

    [StringLength(350)]
    public string? CompanyAddress { get; set; }

    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(150)]
    public string? DonorEmail { get; set; }

    public bool IsAnonymous { get; set; }

    [Range(10_000, 1_000_000_000_000, ErrorMessage = "Số tiền quyên góp tối thiểu 10.000 VNĐ")]
    public long Amount { get; set; }

    [Required]
    [StringLength(30)]
    public string PaymentMethod { get; set; } = "VietQR";

    [Required]
    [StringLength(50)]
    public string TransferCode { get; set; } = string.Empty;

    [StringLength(80)]
    public string? BankRefId { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = "Pending";

    public bool TaxCertificateIssued { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Campaign? Campaign { get; set; }
    public Pledge? Pledge { get; set; }
    public User? User { get; set; }
}

public class Beneficiary
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    public string BeneficiaryType { get; set; } = "Household";

    [Required(ErrorMessage = "Vui lòng nhập tên hộ dân hoặc đơn vị")]
    [StringLength(200)]
    public string FullNameOrUnit { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tỉnh/thành")]
    [StringLength(100)]
    public string Province { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Ward { get; set; }

    [StringLength(200)]
    public string? HamletOrAddress { get; set; }

    [Range(1, 50, ErrorMessage = "Số nhân khẩu từ 1 đến 50")]
    public int? HouseholdSize { get; set; }

    [StringLength(50)]
    public string? IdentityCode { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public ICollection<Disbursement> Disbursements { get; set; } = [];
    public ICollection<HouseholdDisbursement> HouseholdDisbursements { get; set; } = [];
}

public class Disbursement
{
    public int Id { get; set; }
    public int CampaignId { get; set; }
    public int BeneficiaryId { get; set; }

    [Range(10_000, 10_000_000_000_000, ErrorMessage = "Số tiền giải ngân tối thiểu 10.000 VNĐ")]
    public long Amount { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập nội dung chi")]
    [StringLength(500)]
    public string Purpose { get; set; } = string.Empty;

    [StringLength(500)]
    public string? ProofImageUrl { get; set; }

    public int CreatedBy { get; set; }
    public int? ApprovedBy { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = "Draft";

    public DateTime? DisbursedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Campaign? Campaign { get; set; }
    public Beneficiary? Beneficiary { get; set; }
    public User? Creator { get; set; }
    public User? Approver { get; set; }
    public ICollection<HouseholdDisbursement> HouseholdDisbursements { get; set; } = [];
}

public class HouseholdDisbursement
{
    public int Id { get; set; }
    public int DisbursementId { get; set; }
    public int BeneficiaryId { get; set; }

    [Range(0, 10_000_000_000_000, ErrorMessage = "Số tiền không hợp lệ")]
    public long CashAmount { get; set; }

    [StringLength(250)]
    public string? InKindItem { get; set; }

    [Range(0, 10_000_000_000_000, ErrorMessage = "Giá trị hiện vật không hợp lệ")]
    public long InKindValue { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập hạng mục hỗ trợ")]
    [StringLength(100)]
    public string SupportCategory { get; set; } = "Cứu trợ khẩn cấp";

    public DateTime? DeliveredAt { get; set; }

    [StringLength(500)]
    public string? ProofPhotoUrl { get; set; }

    public bool IsConfirmedReceived { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Disbursement? Disbursement { get; set; }
    public Beneficiary? Beneficiary { get; set; }
}

public class CampaignFinancialSummary
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string AgencyName { get; set; } = string.Empty;
    public long TargetAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public long TotalConfirmedDonations { get; set; }
    public int ConfirmedDonationCount { get; set; }
    public long TotalPledgedAmount { get; set; }
    public long TotalDisbursedAmount { get; set; }
    public long RemainingBalance { get; set; }

    [NotMapped]
    public int ProgressPercent => TargetAmount <= 0
        ? 0
        : (int)Math.Min(100, Math.Round((double)TotalConfirmedDonations * 100 / TargetAmount));

    [NotMapped]
    public bool IsAcceptingDonations =>
        Status == "Active" && DateTime.Now >= StartDate && DateTime.Now <= EndDate;
}
