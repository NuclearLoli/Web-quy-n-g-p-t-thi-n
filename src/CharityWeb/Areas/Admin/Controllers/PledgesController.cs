using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Accountant}")]
public class PledgesController(CharityDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var query = db.Pledges
            .AsNoTracking()
            .Include(p => p.Campaign)
            .Include(p => p.Donations)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.CompanyName.Contains(term) || p.TaxCode.Contains(term));
        }

        ViewBag.Query = q;
        return View(await query.OrderByDescending(p => p.Id).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Campaigns = await db.Campaigns.AsNoTracking().Where(c => c.Status == "Active").ToListAsync();
        return View(new Pledge());
    }

    [HttpPost]
    public async Task<IActionResult> Create(Pledge model)
    {
        ModelState.Remove(nameof(Pledge.Campaign));
        if (!ModelState.IsValid)
        {
            ViewBag.Campaigns = await db.Campaigns.AsNoTracking().Where(c => c.Status == "Active").ToListAsync();
            return View(model);
        }

        model.CreatedAt = DateTime.Now;
        db.Pledges.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã ghi nhận cam kết từ {model.CompanyName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var pledge = await db.Pledges.FindAsync(id);
        if (pledge is null) return NotFound();

        pledge.Status = "Cancelled";
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã hủy cam kết.";
        return RedirectToAction(nameof(Index));
    }
}
