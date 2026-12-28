using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Staff},{Roles.Accountant}")]
public class BeneficiariesController(CharityDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var query = db.Beneficiaries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(b =>
                b.FullNameOrUnit.Contains(term) ||
                b.Province.Contains(term) ||
                (b.IdentityCode != null && b.IdentityCode.Contains(term)));
        }

        ViewBag.Query = q;
        return View(await query.OrderByDescending(b => b.Id).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View(new Beneficiary());

    [HttpPost]
    public async Task<IActionResult> Create(Beneficiary model)
    {
        if (!string.IsNullOrWhiteSpace(model.IdentityCode))
        {
            var code = model.IdentityCode.Trim();
            if (await db.Beneficiaries.AnyAsync(b => b.IdentityCode == code))
                ModelState.AddModelError(nameof(Beneficiary.IdentityCode), "Mã định danh này đã tồn tại — cảnh báo trùng lặp đối tượng hỗ trợ!");
            model.IdentityCode = code;
        }
        else
        {
            model.IdentityCode = null;
        }

        if (!ModelState.IsValid)
            return View(model);

        model.CreatedAt = DateTime.Now;
        db.Beneficiaries.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã thêm đối tượng thụ hưởng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.Beneficiaries.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Beneficiary model)
    {
        if (id != model.Id) return BadRequest();
        var existing = await db.Beneficiaries.FindAsync(id);
        if (existing is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(model.IdentityCode))
        {
            var code = model.IdentityCode.Trim();
            if (await db.Beneficiaries.AnyAsync(b => b.IdentityCode == code && b.Id != id))
                ModelState.AddModelError(nameof(Beneficiary.IdentityCode), "Mã định danh bị trùng với hồ sơ khác.");
            model.IdentityCode = code;
        }
        else
        {
            model.IdentityCode = null;
        }

        if (!ModelState.IsValid)
            return View(model);

        existing.BeneficiaryType = model.BeneficiaryType;
        existing.FullNameOrUnit = model.FullNameOrUnit;
        existing.Province = model.Province;
        existing.Ward = model.Ward;
        existing.HamletOrAddress = model.HamletOrAddress;
        existing.HouseholdSize = model.HouseholdSize;
        existing.IdentityCode = model.IdentityCode;
        existing.Notes = model.Notes;

        await db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật hồ sơ thụ hưởng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.Beneficiaries.FindAsync(id);
        if (item is null) return NotFound();

        if (await db.Disbursements.AnyAsync(d => d.BeneficiaryId == id))
        {
            TempData["Error"] = "Không thể xóa đối tượng đã phát sinh phiếu giải ngân.";
            return RedirectToAction(nameof(Index));
        }

        db.Beneficiaries.Remove(item);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa đối tượng thụ hưởng.";
        return RedirectToAction(nameof(Index));
    }
}
