using CharityWeb.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Controllers;

public class NewsController(CharityDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? category)
    {
        var query = db.GovArticles.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Title.Contains(term) || (a.Summary != null && a.Summary.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(a => a.Category == category);

        ViewBag.Query = q;
        ViewBag.Category = category;
        ViewBag.Categories = await db.GovArticles
            .AsNoTracking()
            .Select(a => a.Category)
            .Distinct()
            .ToListAsync();

        var list = await query.OrderByDescending(a => a.PublishedAt).ToListAsync();
        return View(list);
    }
}
