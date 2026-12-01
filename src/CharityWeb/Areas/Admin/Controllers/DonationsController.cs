using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Accountant}")]
public class DonationsController(CharityDbContext db, CharityService charityService) : Controller
{
    public async Task<IActionResult> Index(string? q, string? status, string? donorType)
    {
        var query = db.Donations
            .AsNoTracking()
            .Include(d => d.Campaign)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(d =>
                d.TransferCode.Contains(term) ||
                d.DonorName.Contains(term) ||
                (d.TaxCode != null && d.TaxCode.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(d => d.Status == status);

        if (!string.IsNullOrWhiteSpace(donorType))
            query = query.Where(d => d.DonorType == donorType);

        ViewBag.Query = q;
        ViewBag.Status = status;
        ViewBag.DonorType = donorType;

        return View(await query.OrderByDescending(d => d.Id).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(int id, string? bankRefId)
    {
        var (success, error) = await charityService.ConfirmDonationAsync(id, bankRefId);
        TempData[success ? "Success" : "Error"] = success
            ? "Đã xác nhận tiền vào quỹ và cập nhật sao kê công khai."
            : error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id)
    {
        var donation = await db.Donations.FindAsync(id);
        if (donation is null) return NotFound();

        if (donation.Status == "Confirmed")
        {
            TempData["Error"] = "Không thể hủy giao dịch đã xác nhận vào quỹ.";
            return RedirectToAction(nameof(Index));
        }

        donation.Status = "Rejected";
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã đánh dấu từ chối giao dịch chưa thanh toán.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> IssueTaxCertificate(int id)
    {
        var donation = await db.Donations.FindAsync(id);
        if (donation is null) return NotFound();

        if (donation.DonorType != "Corporate" || donation.Status != "Confirmed")
        {
            TempData["Error"] = "Chỉ cấp biên bản xác nhận tài trợ cho doanh nghiệp đã xác nhận tiền.";
            return RedirectToAction(nameof(Index));
        }

        donation.TaxCertificateIssued = true;
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã cấp biên bản xác nhận tài trợ (MST: {donation.TaxCode}).";
        return RedirectToAction(nameof(Index));
    }
}
