using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Accountant},{Roles.Staff}")]
public class DashboardController(CharityDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Summaries = await db.CampaignSummaries.AsNoTracking().ToListAsync();
        ViewBag.PendingDonationsCount = await db.Donations.CountAsync(d => d.Status == "Pending");
        ViewBag.DraftDisbursementsCount = await db.Disbursements.CountAsync(d => d.Status == "Draft");
        ViewBag.ActivePledgesCount = await db.Pledges.CountAsync(p => p.Status != "Cancelled" && p.Status != "Fulfilled");
        return View();
    }
}
