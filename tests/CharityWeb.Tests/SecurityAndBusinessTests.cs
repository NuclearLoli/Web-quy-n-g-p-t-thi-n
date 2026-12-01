using System.Net;
using System.Net.Http.Json;
using System.Text;
using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CharityWeb.Tests;

public class SecurityAndBusinessTests(CharityWebFactory factory) : IClassFixture<CharityWebFactory>
{
    private HttpClient CreateNoRedirectClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task UnauthenticatedUser_VisitingHomePage_RedirectsToLogin()
    {
        var client = CreateNoRedirectClient();
        var res = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location?.ToString());
    }

    [Fact]
    public async Task UnauthenticatedUser_CannotAccessAdminDashboard_RedirectsToLogin()
    {
        var client = CreateNoRedirectClient();
        var res = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location?.ToString());
    }

    [Fact]
    public async Task DonorUser_CannotAccessAdminCampaigns_Returns403Forbidden()
    {
        var client = CreateNoRedirectClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");

        var res = await client.GetAsync("/Admin/Campaigns");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/AccessDenied", res.Headers.Location?.ToString());
    }

    [Fact]
    public async Task StaffUser_CannotApproveDisbursement_Returns403()
    {
        var client = CreateNoRedirectClient();
        await CharityWebFactory.LoginAsAsync(client, "canbo@nghean.gov.vn");

        var token = await CharityWebFactory.ExtractAntiForgeryTokenAsync(client, "/Admin/Disbursements");
        var res = await client.PostAsync("/Admin/Disbursements/Approve/1", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        }));

        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/AccessDenied", res.Headers.Location?.ToString());
    }

    [Fact]
    public async Task PostWithoutAntiforgeryToken_IsRejectedWith400()
    {
        var client = CreateNoRedirectClient();
        var res = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "admin@thiennguyen.gov.vn",
            ["Password"] = "123456"
        }));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task AnonymousDonation_DoesNotExposeRealNameInPublicStatement()
    {
        var client = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");
        var html = await client.GetStringAsync("/Statement");

        // Trong seed.sql, Nguyễn Văn Bảo có IsAnonymous = 1
        Assert.Contains("Nhà hảo tâm ẩn danh", html);
        Assert.DoesNotContain("Nguyễn Văn Bảo", html);
    }

    [Fact]
    public async Task ClosedOrExpiredCampaign_RejectsNewDonation()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<CharityService>();

        var admin = await db.Users.FirstAsync(u => u.Role == Roles.Admin);
        var expired = new Campaign
        {
            Code = "EXPIRED26",
            Title = "Chiến dịch hết hạn",
            Category = "Disaster",
            Description = "Test hết hạn",
            AgencyName = "MTTQ",
            BankCode = "VCB",
            BankAccountNo = "1111222233",
            BankAccountName = "TEST",
            TargetAmount = 10_000_000,
            StartDate = DateTime.Today.AddMonths(-2),
            EndDate = DateTime.Today.AddDays(-1),
            DistributionDeadline = DateOnly.FromDateTime(DateTime.Today.AddDays(10)),
            Status = "Active",
            CreatedBy = admin.Id
        };
        db.Campaigns.Add(expired);
        await db.SaveChangesAsync();

        var (ok, _, error) = await service.CreateDonationAsync(new CreateDonationInput
        {
            CampaignId = expired.Id,
            DonorType = "Individual",
            DonorName = "Người test",
            Amount = 100_000
        }, null);

        Assert.False(ok);
        Assert.Contains("hết thời hạn", error);
    }

    [Fact]
    public async Task CorporateDonationWithoutTaxCode_IsRejected()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<CharityService>();
        var campaign = await db.Campaigns.FirstAsync(c => c.Code == "CUUTRO26");

        var (ok, _, error) = await service.CreateDonationAsync(new CreateDonationInput
        {
            CampaignId = campaign.Id,
            DonorType = "Corporate",
            DonorName = "Công ty XYZ",
            TaxCode = null,
            Amount = 5_000_000
        }, null);

        Assert.False(ok);
        Assert.Contains("Mã số thuế", error);
    }

    [Fact]
    public async Task Disbursement_SameCreatorAndApprover_IsRejected()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<CharityService>();

        var accountant = await db.Users.FirstAsync(u => u.Role == Roles.Accountant);
        var campaign = await db.Campaigns.FirstAsync(c => c.Code == "XNT2026");
        var beneficiary = await db.Beneficiaries.FirstAsync();

        var draft = new Disbursement
        {
            CampaignId = campaign.Id,
            BeneficiaryId = beneficiary.Id,
            Amount = 100_000,
            Purpose = "Test tự duyệt",
            CreatedBy = accountant.Id,
            Status = "Draft"
        };
        db.Disbursements.Add(draft);
        await db.SaveChangesAsync();

        var (ok, error) = await service.ApproveAndDisburseAsync(draft.Id, accountant.Id);
        Assert.False(ok);
        Assert.Contains("kiểm soát chéo", error);
    }

    [Fact]
    public async Task Disbursement_ExceedingRemainingBalance_IsRejected()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<CharityService>();

        var staff = await db.Users.FirstAsync(u => u.Role == Roles.Staff);
        var accountant = await db.Users.FirstAsync(u => u.Role == Roles.Accountant);
        var campaign = await db.Campaigns.FirstAsync(c => c.Code == "CUUTRO26");
        var beneficiary = await db.Beneficiaries.FirstAsync();

        var overDraft = new Disbursement
        {
            CampaignId = campaign.Id,
            BeneficiaryId = beneficiary.Id,
            Amount = 999_999_999,
            Purpose = "Test chi vượt quỹ",
            CreatedBy = staff.Id,
            Status = "Draft"
        };
        db.Disbursements.Add(overDraft);
        await db.SaveChangesAsync();

        var (ok, error) = await service.ApproveAndDisburseAsync(overDraft.Id, accountant.Id);
        Assert.False(ok);
        Assert.Contains("không đủ", error);
    }

    [Fact]
    public async Task FileUpload_InvalidMagicBytes_IsRejected()
    {
        var fakeExeBytes = Encoding.UTF8.GetBytes("MZ<script>alert(1)</script>");
        await using var ms = new MemoryStream(fakeExeBytes);
        IFormFile fakeJpg = new FormFile(ms, 0, fakeExeBytes.Length, "proofFile", "evil.jpg");

        var (ok, _, error) = await FileUploadHelper.SaveProofAsync(fakeJpg, Path.GetTempPath());
        Assert.False(ok);
        Assert.Contains("không khớp", error);
    }

    [Fact]
    public async Task PublicStatement_SearchWithSqlInjectionPayload_Returns200Safely()
    {
        var client = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");
        var res = await client.GetAsync("/Statement?q=' OR 1=1 --");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SqlException", html);
    }

    [Fact]
    public async Task PublicStatement_XssPayloadInDonorName_IsHtmlEncoded()
    {
        var client = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");
        var campaignId = 1;

        var token = await CharityWebFactory.ExtractAntiForgeryTokenAsync(client, $"/Donate/Create?campaignId={campaignId}");
        var postRes = await client.PostAsync("/Donate/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CampaignId"] = campaignId.ToString(),
            ["DonorType"] = "Individual",
            ["DonorName"] = "<script>alert('XSS')</script>",
            ["Amount"] = "50000",
            ["PaymentMethod"] = "VietQR"
        }));
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);

        // Xác nhận bằng Accountant để hiển thị lên sao kê công khai
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<CharityService>();
            var xssDonation = await db.Donations.OrderByDescending(d => d.Id).FirstAsync();
            await service.ConfirmDonationAsync(xssDonation.Id, "REF-XSS-TEST");
        }

        var statementHtml = await client.GetStringAsync("/Statement");
        Assert.DoesNotContain("<script>alert('XSS')</script>", statementHtml);
        Assert.Contains("&lt;script&gt;alert(&#x27;XSS&#x27;)&lt;/script&gt;", statementHtml);
    }

    [Fact]
    public async Task PublicHomeAndNewsPage_RenderGovArticlesOnWhiteLayout()
    {
        var client = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");

        var homeHtml = await client.GetStringAsync("/");
        Assert.Contains("bg-white", homeHtml);
        Assert.Contains("1. Chiến dịch &amp; Quyên góp", homeHtml);
        Assert.Contains("2. Sao kê Thu – Chi công khai", homeHtml);
        Assert.Contains("3. Tin tức từ Chính phủ", homeHtml);

        var campaignsHtml = await client.GetStringAsync("/Home/Campaigns");
        Assert.Contains("CUUTRO26", campaignsHtml);

        var newsHtml = await client.GetStringAsync("/News");
        Assert.Contains("baochinhphu.vn", newsHtml);
        Assert.Contains("/images/news/news-law.svg", newsHtml);
    }

    [Fact]
    public async Task AdminNews_RejectsJavascriptSchemeUrl()
    {
        var client = CreateNoRedirectClient();
        await CharityWebFactory.LoginAsAsync(client, "admin@thiennguyen.gov.vn");

        var token = await CharityWebFactory.ExtractAntiForgeryTokenAsync(client, "/Admin/News/Create");
        var res = await client.PostAsync("/Admin/News/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "XSS Link Test",
            ["SourceName"] = "baochinhphu.vn",
            ["SourceUrl"] = "javascript:alert(1)",
            ["Category"] = "Test"
        }));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("href=\"javascript:alert(1)\"", html);
    }

    [Fact]
    public async Task AdminAndDonor_SeeCompletelyDifferentPortals()
    {
        // 1. Người dân vào "/" -> thấy Cổng Người dân, KHÔNG thấy Cổng Quản trị nội bộ
        var donorClient = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(donorClient, "minhanh@gmail.com");
        var donorHome = await donorClient.GetStringAsync("/");
        Assert.Contains("Chức năng chính", donorHome);
        Assert.DoesNotContain("Cổng Quản Trị Nội Bộ", donorHome);

        // 2. Admin vào "/" -> tự động điều hướng sang Cổng Quản trị Nội bộ có Sidebar đầy đủ tính năng
        var adminNoRedirect = CreateNoRedirectClient();
        await CharityWebFactory.LoginAsAsync(adminNoRedirect, "admin@thiennguyen.gov.vn");
        var rootRes = await adminNoRedirect.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, rootRes.StatusCode);
        Assert.Equal("/Admin", rootRes.Headers.Location?.ToString());

        var adminPortal = await adminNoRedirect.GetStringAsync("/Admin/Dashboard");
        Assert.Contains("Cổng Quản Trị Nội Bộ", adminPortal);
        Assert.Contains("Quản lý Chiến dịch", adminPortal);
        Assert.Contains("Tài khoản &amp; Phân quyền", adminPortal);

        // 3. Kế toán vào "/Admin/Dashboard" -> chỉ thấy các mục thuộc quyền Kế toán, không thấy mục riêng của Admin
        var accClient = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(accClient, "ketoan@thiennguyen.gov.vn");
        var accPortal = await accClient.GetStringAsync("/Admin/Dashboard");
        Assert.Contains("Đối soát Khoản thu", accPortal);
        Assert.Contains("Giải ngân &amp; Chứng từ", accPortal);
        Assert.DoesNotContain("Tài khoản &amp; Phân quyền", accPortal);
        Assert.DoesNotContain("Quản lý Chiến dịch", accPortal);
    }

    [Fact]
    public async Task LookupTaxCode_ValidCodeReturnsNameAndAddress_InvalidCodeIsRejected()
    {
        var client = factory.CreateClient();
        await CharityWebFactory.LoginAsAsync(client, "minhanh@gmail.com");

        // Tra cứu MST thật (Viettel 0100109106) -> trả về đủ Tên & Địa chỉ công ty
        var validRes = await client.GetFromJsonAsync<TaxLookupResult>("/Donate/LookupTaxCode?taxCode=0100109106");
        Assert.NotNull(validRes);
        Assert.True(validRes.Found);
        Assert.Contains("VIỄN THÔNG QUÂN ĐỘI", validRes.CompanyName, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(validRes.CompanyAddress));

        // MST sai định dạng (chặn SSRF/path traversal)
        var invalidRes = await client.GetFromJsonAsync<TaxLookupResult>("/Donate/LookupTaxCode?taxCode=../../etc/passwd");
        Assert.NotNull(invalidRes);
        Assert.False(invalidRes.Found);
    }
}
