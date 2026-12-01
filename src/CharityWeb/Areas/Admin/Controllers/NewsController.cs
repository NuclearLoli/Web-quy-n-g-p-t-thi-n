using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Staff}")]
public class NewsController(CharityDbContext db, GovNewsService govNewsService) : Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var query = db.GovArticles.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Title.Contains(term) || a.SourceName.Contains(term));
        }

        ViewBag.Query = q;
        return View(await query.OrderByDescending(a => a.PublishedAt).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> SyncFromGov(CancellationToken ct)
    {
        var (success, _, message) = await govNewsService.SyncFromGovernmentFeedsAsync(ct);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Create() => View(new GovArticle());

    [HttpPost]
    public async Task<IActionResult> Create(GovArticle model)
    {
        if (!Uri.TryCreate(model.SourceUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            ModelState.AddModelError(nameof(GovArticle.SourceUrl), "Chỉ chấp nhận đường dẫn http:// hoặc https:// hợp lệ.");
        }

        if (await db.GovArticles.AnyAsync(a => a.SourceUrl == model.SourceUrl.Trim()))
            ModelState.AddModelError(nameof(GovArticle.SourceUrl), "Bài viết với đường dẫn này đã tồn tại.");

        if (!ModelState.IsValid)
            return View(model);

        model.SourceUrl = model.SourceUrl.Trim();
        if (string.IsNullOrWhiteSpace(model.ImageUrl))
            model.ImageUrl = "/images/news/news-gov.svg";
        model.FetchedAt = DateTime.Now;
        db.GovArticles.Add(model);
        await db.SaveChangesAsync();

        TempData["Success"] = "Đã đăng bài viết từ nguồn Chính phủ.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.GovArticles.FindAsync(id);
        if (item is null) return NotFound();

        db.GovArticles.Remove(item);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa bài viết.";
        return RedirectToAction(nameof(Index));
    }
}
