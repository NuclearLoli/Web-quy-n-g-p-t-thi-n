using System.Security.Claims;
using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class CampaignsController(CharityDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q, string? status)
    {
        var query = db.CampaignSummaries.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.Title.Contains(term) || c.Code.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);

        ViewBag.Query = q;
        ViewBag.Status = status;
        return View(await query.OrderByDescending(c => c.Id).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View(new Campaign
    {
        StartDate = DateTime.Today,
        EndDate = DateTime.Today.AddMonths(1),
        DistributionDeadline = DateOnly.FromDateTime(DateTime.Today.AddMonths(2))
    });

    [HttpPost]
    public async Task<IActionResult> Create(Campaign model)
    {
        ModelState.Remove(nameof(Campaign.Creator));
        if (model.EndDate <= model.StartDate)
            ModelState.AddModelError(nameof(Campaign.EndDate), "Ngày kết thúc phải sau ngày bắt đầu.");

        if (await db.Campaigns.AnyAsync(c => c.Code == model.Code.Trim().ToUpper()))
            ModelState.AddModelError(nameof(Campaign.Code), "Mã chiến dịch đã tồn tại.");

        if (!ModelState.IsValid)
            return View(model);

        model.Code = model.Code.Trim().ToUpperInvariant();
        model.CreatedBy = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        model.CreatedAt = DateTime.Now;

        db.Campaigns.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã tạo chiến dịch {model.Code}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var campaign = await db.Campaigns.FindAsync(id);
        return campaign is null ? NotFound() : View(campaign);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Campaign model)
    {
        if (id != model.Id) return BadRequest();
        ModelState.Remove(nameof(Campaign.Creator));
        if (model.EndDate <= model.StartDate)
            ModelState.AddModelError(nameof(Campaign.EndDate), "Ngày kết thúc phải sau ngày bắt đầu.");

        if (!ModelState.IsValid)
            return View(model);

        var existing = await db.Campaigns.FindAsync(id);
        if (existing is null) return NotFound();

        existing.Title = model.Title;
        existing.Category = model.Category;
        existing.Description = model.Description;
        existing.AgencyName = model.AgencyName;
        existing.BankCode = model.BankCode;
        existing.BankAccountNo = model.BankAccountNo;
        existing.BankAccountName = model.BankAccountName;
        existing.TargetAmount = model.TargetAmount;
        existing.StartDate = model.StartDate;
        existing.EndDate = model.EndDate;
        existing.DistributionDeadline = model.DistributionDeadline;
        existing.Status = model.Status;

        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã cập nhật chiến dịch {existing.Code}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Close(int id)
    {
        var campaign = await db.Campaigns.FindAsync(id);
        if (campaign is null) return NotFound();

        campaign.Status = "Closed";
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã khóa tiếp nhận quyên góp cho chiến dịch {campaign.Code}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var campaign = await db.Campaigns.FindAsync(id);
        if (campaign is null) return NotFound();

        var hasRecords = await db.Donations.AnyAsync(d => d.CampaignId == id)
            || await db.Disbursements.AnyAsync(x => x.CampaignId == id)
            || await db.Pledges.AnyAsync(p => p.CampaignId == id);

        if (hasRecords)
        {
            TempData["Error"] = "Không thể xóa chiến dịch đã phát sinh giao dịch tài chính. Hãy chuyển sang trạng thái Đóng (Closed).";
            return RedirectToAction(nameof(Index));
        }

        db.Campaigns.Remove(campaign);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa chiến dịch nháp.";
        return RedirectToAction(nameof(Index));
    }
}
