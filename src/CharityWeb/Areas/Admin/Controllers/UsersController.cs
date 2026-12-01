using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class UsersController(CharityDbContext db, IPasswordHasher<User> hasher) : Controller
{
    public async Task<IActionResult> Index(string? q, string? role)
    {
        var query = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        ViewBag.Query = q;
        ViewBag.Role = role;
        return View(await query.OrderBy(u => u.Id).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View(new User { Role = Roles.Staff });

    [HttpPost]
    public async Task<IActionResult> Create(User model, string plainPassword)
    {
        ModelState.Remove(nameof(Models.User.PasswordHash));
        if (string.IsNullOrWhiteSpace(plainPassword) || plainPassword.Length < 6)
            ModelState.AddModelError(string.Empty, "Mật khẩu tối thiểu 6 ký tự.");

        var email = model.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
            ModelState.AddModelError(nameof(Models.User.Email), "Email đã tồn tại.");

        if (!ModelState.IsValid)
            return View(model);

        model.Email = email;
        model.PasswordHash = hasher.HashPassword(model, plainPassword);
        model.IsActive = true;
        model.CreatedAt = DateTime.Now;

        db.Users.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã tạo tài khoản {model.Email} ({model.Role}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsActive = !user.IsActive;
        await db.SaveChangesAsync();
        TempData["Success"] = $"Đã {(user.IsActive ? "kích hoạt" : "khóa")} tài khoản {user.Email}.";
        return RedirectToAction(nameof(Index));
    }
}
