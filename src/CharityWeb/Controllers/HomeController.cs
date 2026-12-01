using CharityWeb.Data;
using CharityWeb.Models;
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

        var vm = new HomeIndexViewModel
        {
            Campaigns = featuredCampaigns,
            TotalSystemDonations = allSummaries.Sum(x => x.TotalConfirmedDonations),
            TotalSystemPledged = allSummaries.Sum(x => x.TotalPledgedAmount),
            TotalSystemDisbursed = allSummaries.Sum(x => x.TotalDisbursedAmount)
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

        var disbursements = await db.Disbursements
            .AsNoTracking()
            .Include(x => x.Beneficiary)
            .Where(x => x.CampaignId == id && x.Status == "Disbursed")
            .OrderByDescending(x => x.DisbursedAt)
            .Select(x => new PublicDisbursementDto
            {
                Id = x.Id,
                CampaignCode = campaign.Code,
                RecipientDisplay = x.Beneficiary!.BeneficiaryType == "LocalAuthority"
                    ? x.Beneficiary.FullNameOrUnit
                    : $"Hộ dân tại {x.Beneficiary.Ward}, {x.Beneficiary.Province}",
                Province = x.Beneficiary.Province,
                Amount = x.Amount,
                Purpose = x.Purpose,
                ProofImageUrl = x.ProofImageUrl,
                DisbursedAt = x.DisbursedAt
            })
            .ToListAsync();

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
