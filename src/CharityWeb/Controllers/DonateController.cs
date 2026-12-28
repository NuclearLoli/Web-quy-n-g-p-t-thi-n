using System.Security.Claims;
using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Controllers;

[Authorize]
public class DonateController(
    CharityDbContext db,
    CharityService charityService,
    TaxLookupService taxLookup) : Controller
{
    [HttpGet]
    public async Task<IActionResult> LookupTaxCode(string taxCode, CancellationToken ct)
    {
        var result = await taxLookup.LookupAsync(taxCode, ct);
        return Json(result);
    }
    [HttpGet]
    public async Task<IActionResult> Create(int campaignId, int? pledgeId = null)
    {
        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == campaignId);
        if (campaign is null)
            return NotFound();

        if (!campaign.IsAcceptingDonations)
        {
            TempData["Error"] = "Chiến dịch này đã đóng hoặc hết thời hạn tiếp nhận quyên góp theo Nghị định 93/2021.";
            return RedirectToAction("Details", "Home", new { id = campaignId });
        }

        ViewBag.Campaign = campaign;
        ViewBag.Pledges = await db.Pledges
            .AsNoTracking()
            .Where(p => p.CampaignId == campaignId && p.Status != "Cancelled" && p.Status != "Fulfilled")
            .ToListAsync();

        var input = new CreateDonationInput
        {
            CampaignId = campaignId,
            PledgeId = pledgeId,
            DonorType = pledgeId.HasValue ? "Corporate" : "Individual",
            PaymentMethod = pledgeId.HasValue ? "CorporateUNC" : "VietQR",
            DonorName = User.Identity?.IsAuthenticated == true ? (User.Identity.Name ?? string.Empty) : string.Empty,
            DonorEmail = User.FindFirstValue(ClaimTypes.Email)
        };

        return View(input);
    }

    [HttpPost]
    [EnableRateLimiting("donate")]
    public async Task<IActionResult> Create(CreateDonationInput input)
    {
        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == input.CampaignId);
        if (campaign is null)
            return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.Campaign = campaign;
            ViewBag.Pledges = await db.Pledges
                .AsNoTracking()
                .Where(p => p.CampaignId == input.CampaignId && p.Status != "Cancelled" && p.Status != "Fulfilled")
                .ToListAsync();
            return View(input);
        }

        int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
        var (success, donation, error) = await charityService.CreateDonationAsync(input, userId);

        if (!success || donation is null)
        {
            ModelState.AddModelError(string.Empty, error ?? "Không thể tạo giao dịch.");
            ViewBag.Campaign = campaign;
            ViewBag.Pledges = await db.Pledges
                .AsNoTracking()
                .Where(p => p.CampaignId == input.CampaignId && p.Status != "Cancelled" && p.Status != "Fulfilled")
                .ToListAsync();
            return View(input);
        }

        return RedirectToAction("QrCheckout", new { id = donation.Id, code = donation.TransferCode });
    }

    [HttpGet]
    public async Task<IActionResult> QrCheckout(int id, string code)
    {
        var donation = await db.Donations
            .AsNoTracking()
            .Include(d => d.Campaign)
            .FirstOrDefaultAsync(d => d.Id == id && d.TransferCode == code);

        if (donation?.Campaign is null)
            return NotFound();

        var vm = new DonationQrViewModel
        {
            Donation = donation,
            Campaign = donation.Campaign,
            VietQrUrl = CharityService.BuildVietQrUrl(donation.Campaign, donation.Amount, donation.TransferCode)
        };
        return View(vm);
    }
}
