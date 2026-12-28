using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Controllers;

public class HomeController(CharityDbContext db) : Controller
{
    public async Task<IActionResult> Index(bool preview = false)
    {
        if (!preview && (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Accountant) || User.IsInRole(Roles.Staff)))
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

        var allSummaries = await db.CampaignSummaries.AsNoTracking().ToListAsync();
        var featuredCampaigns = allSummaries
            .Where(c => c.Status == "Active")
            .OrderBy(c => c.EndDate)
            .Take(2)
            .ToList();

        var articles = await db.GovArticles
            .AsNoTracking()
            .OrderByDescending(a => a.PublishedAt)
            .Take(3)
            .ToListAsync();

        var householdRows = await db.HouseholdDisbursements
            .AsNoTracking()
            .Include(h => h.Beneficiary)
            .Include(h => h.Disbursement).ThenInclude(d => d!.Campaign)
            .Where(h => h.Disbursement!.Status == "Disbursed" && h.Beneficiary!.BeneficiaryType == "Household")
            .OrderByDescending(h => h.DeliveredAt ?? h.Disbursement!.DisbursedAt)
            .Select(h => new
            {
                h.Id,
                h.BeneficiaryId,
                h.DisbursementId,
                CampaignCode = h.Disbursement!.Campaign!.Code,
                CampaignTitle = h.Disbursement.Campaign.Title,
                h.Beneficiary!.FullNameOrUnit,
                h.Beneficiary.IdentityCode,
                h.Beneficiary.Province,
                h.Beneficiary.Ward,
                h.Beneficiary.HamletOrAddress,
                h.CashAmount,
                h.InKindItem,
                h.InKindValue,
                h.SupportCategory,
                DeliveredAt = h.DeliveredAt ?? h.Disbursement.DisbursedAt,
                ProofPhotoUrl = h.ProofPhotoUrl ?? h.Disbursement.ProofImageUrl,
                h.IsConfirmedReceived
            })
            .Take(5)
            .ToListAsync();

        var recentHouseholds = householdRows.Select(x => new HouseholdStatementItemDto
        {
            Id = x.Id,
            BeneficiaryId = x.BeneficiaryId,
            DisbursementId = x.DisbursementId,
            CampaignCode = x.CampaignCode,
            CampaignTitle = x.CampaignTitle,
            HouseholdName = x.FullNameOrUnit,
            MaskedIdentityCode = CharityService.MaskIdentityCode(x.IdentityCode),
            Province = x.Province,
            Ward = x.Ward,
            HamletOrAddress = x.HamletOrAddress,
            CashAmount = x.CashAmount,
            InKindItem = x.InKindItem,
            InKindValue = x.InKindValue,
            SupportCategory = x.SupportCategory,
            DeliveredAt = x.DeliveredAt,
            ProofPhotoUrl = x.ProofPhotoUrl,
            IsConfirmedReceived = x.IsConfirmedReceived
        }).ToList();

        var totalHouseholds = await db.HouseholdDisbursements
            .AsNoTracking()
            .Where(h => h.Disbursement!.Status == "Disbursed")
            .Select(h => h.BeneficiaryId)
            .Distinct()
            .CountAsync();

        var vm = new HomeIndexViewModel
        {
            Campaigns = featuredCampaigns,
            GovArticles = articles,
            RecentHouseholdAids = recentHouseholds,
            TotalSystemDonations = allSummaries.Sum(x => x.TotalConfirmedDonations),
            TotalSystemPledged = allSummaries.Sum(x => x.TotalPledgedAmount),
            TotalSystemDisbursed = allSummaries.Sum(x => x.TotalDisbursedAmount),
            TotalHouseholdsSupported = totalHouseholds
        };

        return View(vm);
    }

    public async Task<IActionResult> Campaigns(string? q, string? category, string? status)
    {
        var summaryQuery = db.CampaignSummaries.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            summaryQuery = summaryQuery.Where(c =>
                c.Title.Contains(term) || c.Code.Contains(term) || c.AgencyName.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var catIds = await db.Campaigns
                .AsNoTracking()
                .Where(c => c.Category == category)
                .Select(c => c.Id)
                .ToListAsync();
            summaryQuery = summaryQuery.Where(c => catIds.Contains(c.Id));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            summaryQuery = summaryQuery.Where(c => c.Status == status);
        }

        var campaigns = await summaryQuery
            .OrderByDescending(c => c.Status == "Active")
            .ThenBy(c => c.EndDate)
            .ToListAsync();

        var vm = new HomeIndexViewModel
        {
            Query = q,
            Category = category,
            Status = status,
            Campaigns = campaigns
        };

        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (campaign is null)
            return NotFound();

        var summary = await db.CampaignSummaries.AsNoTracking().FirstAsync(c => c.Id == id);

        var pledges = await db.Pledges
            .AsNoTracking()
            .Where(p => p.CampaignId == id && p.Status != "Cancelled")
            .Select(p => new PublicPledgeDto
            {
                Id = p.Id,
                CompanyName = p.CompanyName,
                TaxCode = p.TaxCode,
                PledgedAmount = p.PledgedAmount,
                PaidAmount = p.Donations.Where(d => d.Status == "Confirmed").Sum(d => (long?)d.Amount) ?? 0,
                EarmarkedProvince = p.EarmarkedProvince,
                Status = p.Status
            })
            .ToListAsync();

        var donations = await db.Donations
            .AsNoTracking()
            .Where(d => d.CampaignId == id && d.Status == "Confirmed")
            .OrderByDescending(d => d.PaidAt)
            .Take(20)
            .Select(d => new PublicDonationDto
            {
                Id = d.Id,
                CampaignCode = campaign.Code,
                CampaignTitle = campaign.Title,
                DonorType = d.DonorType,
                DisplayName = d.IsAnonymous ? "Nhà hảo tâm ẩn danh" : d.DonorName,
                Amount = d.Amount,
                PaymentMethod = d.PaymentMethod,
                TransferCode = d.TransferCode,
                PaidAt = d.PaidAt
            })
            .ToListAsync();

        var rawDisbursements = await db.Disbursements
            .AsNoTracking()
            .Include(x => x.Beneficiary)
            .Where(x => x.CampaignId == id && x.Status == "Disbursed")
            .OrderByDescending(x => x.DisbursedAt)
            .Select(x => new
            {
                x.Id,
                x.Beneficiary!.BeneficiaryType,
                x.Beneficiary.FullNameOrUnit,
                x.Beneficiary.IdentityCode,
                x.Beneficiary.Province,
                x.Amount,
                x.Purpose,
                x.ProofImageUrl,
                x.DisbursedAt
            })
            .ToListAsync();

        var disbursements = rawDisbursements.Select(x => new PublicDisbursementDto
        {
            Id = x.Id,
            CampaignCode = campaign.Code,
            RecipientDisplay = x.BeneficiaryType == "LocalAuthority"
                ? x.FullNameOrUnit
                : $"{x.FullNameOrUnit} ({CharityService.MaskIdentityCode(x.IdentityCode)})",
            Province = x.Province,
            Amount = x.Amount,
            Purpose = x.Purpose,
            ProofImageUrl = x.ProofImageUrl,
            DisbursedAt = x.DisbursedAt
        }).ToList();

        return View(new CampaignDetailViewModel
        {
            Campaign = campaign,
            Summary = summary,
            Pledges = pledges,
            RecentDonations = donations,
            Disbursements = disbursements
        });
    }

    public IActionResult Privacy() => View();

    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
