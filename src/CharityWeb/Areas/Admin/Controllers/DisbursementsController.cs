using System.Security.Claims;
using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Staff},{Roles.Accountant}")]
public class DisbursementsController(
    CharityDbContext db,
    CharityService charityService,
    IWebHostEnvironment env) : Controller
{
    public async Task<IActionResult> Index(string? q, string? status)
    {
        var query = db.Disbursements
            .AsNoTracking()
            .Include(d => d.Campaign)
            .Include(d => d.Beneficiary)
            .Include(d => d.Creator)
            .Include(d => d.Approver)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(d =>
                d.Purpose.Contains(term) ||
                d.Campaign!.Code.Contains(term) ||
                d.Beneficiary!.FullNameOrUnit.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(d => d.Status == status);

        ViewBag.Query = q;
        ViewBag.Status = status;
        return View(await query.OrderByDescending(d => d.Id).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await PopulateDropdownsAsync();
        return View(new Disbursement());
    }

    [HttpPost]
    public async Task<IActionResult> Create(Disbursement model, IFormFile? proofFile)
    {
        ModelState.Remove(nameof(Disbursement.Campaign));
        ModelState.Remove(nameof(Disbursement.Beneficiary));
        ModelState.Remove(nameof(Disbursement.Creator));
        ModelState.Remove(nameof(Disbursement.Approver));

        var (ok, url, uploadErr) = await FileUploadHelper.SaveProofAsync(proofFile, env.WebRootPath);
        if (!ok)
            ModelState.AddModelError(string.Empty, uploadErr!);

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync();
            return View(model);
        }

        model.ProofImageUrl = url;
        model.CreatedBy = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        model.Status = "Draft";
        model.CreatedAt = DateTime.Now;

        db.Disbursements.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã lập phiếu đề xuất giải ngân (chờ Kế toán duyệt).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Accountant}")]
    public async Task<IActionResult> Approve(int id)
    {
        var approverId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var (success, error) = await charityService.ApproveAndDisburseAsync(id, approverId);

        TempData[success ? "Success" : "Error"] = success
            ? "Đã duyệt chi và công khai chứng từ giải ngân."
            : error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Accountant}")]
    public async Task<IActionResult> Reject(int id)
    {
        var item = await db.Disbursements.FindAsync(id);
        if (item is null) return NotFound();

        if (item.Status == "Disbursed")
        {
            TempData["Error"] = "Không thể hủy phiếu đã giải ngân.";
            return RedirectToAction(nameof(Index));
        }

        item.Status = "Rejected";
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã từ chối phiếu chi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateDropdownsAsync()
    {
        ViewBag.Campaigns = await db.CampaignSummaries.AsNoTracking().ToListAsync();
        ViewBag.Beneficiaries = await db.Beneficiaries.AsNoTracking().OrderBy(b => b.FullNameOrUnit).ToListAsync();
    }
}
