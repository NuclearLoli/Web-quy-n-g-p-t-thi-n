using System.ComponentModel.DataAnnotations;

namespace CharityWeb.Models;

public class HomeIndexViewModel
{
    public string? Query { get; set; }
    public string? Category { get; set; }
    public string? Status { get; set; }
    public List<CampaignFinancialSummary> Campaigns { get; set; } = [];
    public List<GovArticle> GovArticles { get; set; } = [];
    public List<PublicDonationDto> RecentDonations { get; set; } = [];
    public long TotalSystemDonations { get; set; }
    public long TotalSystemPledged { get; set; }
    public long TotalSystemDisbursed { get; set; }
}

/// <summary>
/// DTO công khai: tuyệt đối không chứa Email, UserId hay tên thật nếu IsAnonymous = true.
/// </summary>
public class PublicDonationDto
{
    public int Id { get; set; }
    public string CampaignCode { get; set; } = string.Empty;
    public string CampaignTitle { get; set; } = string.Empty;
    public string DonorType { get; set; } = "Individual";
    public string DisplayName { get; set; } = string.Empty;
    public long Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string TransferCode { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
}

public class PublicDisbursementDto
{
    public int Id { get; set; }
    public string CampaignCode { get; set; } = string.Empty;
    public string RecipientDisplay { get; set; } = string.Empty;
    public string Province { get; set; } = string.Empty;
    public long Amount { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string? ProofImageUrl { get; set; }
    public DateTime? DisbursedAt { get; set; }
}

public class PublicPledgeDto
{
    public int Id { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string TaxCode { get; set; } = string.Empty;
    public long PledgedAmount { get; set; }
    public long PaidAmount { get; set; }
    public string? EarmarkedProvince { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class CampaignDetailViewModel
{
    public Campaign Campaign { get; set; } = default!;
    public CampaignFinancialSummary Summary { get; set; } = default!;
    public List<PublicPledgeDto> Pledges { get; set; } = [];
    public List<PublicDonationDto> RecentDonations { get; set; } = [];
    public List<PublicDisbursementDto> Disbursements { get; set; } = [];
}

public class CreateDonationInput
{
    [Required]
    public int CampaignId { get; set; }

    public int? PledgeId { get; set; }

    [Required]
    public string DonorType { get; set; } = "Individual";

    [Required(ErrorMessage = "Vui lòng nhập họ tên hoặc tên doanh nghiệp")]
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
    public string PaymentMethod { get; set; } = "VietQR";
}

public class DonationQrViewModel
{
    public Donation Donation { get; set; } = default!;
    public Campaign Campaign { get; set; } = default!;
    public string VietQrUrl { get; set; } = string.Empty;
}

public class StatementIndexViewModel
{
    public int? CampaignId { get; set; }
    public string? Query { get; set; }
    public string? DonorType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<Campaign> Campaigns { get; set; } = [];
    public List<PublicDonationDto> Donations { get; set; } = [];
    public List<PublicDisbursementDto> Disbursements { get; set; } = [];
    public long FilteredDonationTotal { get; set; }
    public long FilteredDisbursementTotal { get; set; }
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
