using System.Security.Claims;
using System.Text;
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
            .Include(d => d.HouseholdDisbursements)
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
    public async Task<IActionResult> Details(int id)
    {
        var disbursement = await db.Disbursements
            .AsNoTracking()
            .Include(d => d.Campaign)
            .Include(d => d.Beneficiary)
            .Include(d => d.Creator)
            .Include(d => d.Approver)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (disbursement is null)
            return NotFound();

        var items = await db.HouseholdDisbursements
            .AsNoTracking()
            .Include(h => h.Beneficiary)
            .Where(h => h.DisbursementId == id)
            .OrderBy(h => h.Id)
            .ToListAsync();

        var households = await db.Beneficiaries
            .AsNoTracking()
            .Where(b => b.BeneficiaryType == "Household")
            .OrderBy(b => b.FullNameOrUnit)
            .ToListAsync();

        return View(new DisbursementDetailViewModel
        {
            Disbursement = disbursement,
            Items = items,
            Households = households,
            AllocatedCash = items.Sum(x => x.CashAmount)
        });
    }

    [HttpPost]
    public async Task<IActionResult> AddHouseholdAid(int disbursementId, HouseholdDisbursement input, IFormFile? proofPhoto)
    {
        var (okUpload, url, uploadErr) = await FileUploadHelper.SaveProofAsync(proofPhoto, env.WebRootPath);
        if (!okUpload)
        {
            TempData["Error"] = uploadErr;
            return RedirectToAction(nameof(Details), new { id = disbursementId });
        }

        input.ProofPhotoUrl = url;
        var (success, error) = await charityService.AddHouseholdAidAsync(disbursementId, input);
        TempData[success ? "Success" : "Error"] = success
            ? "Đã thêm hộ gia đình vào đợt giải ngân."
            : error;

        return RedirectToAction(nameof(Details), new { id = disbursementId });
    }

    [HttpPost]
    public async Task<IActionResult> ImportHouseholdsCsv(int disbursementId, IFormFile? csvFile)
    {
        if (csvFile is null || csvFile.Length == 0)
        {
            TempData["Error"] = "Vui lòng chọn tệp CSV danh sách hộ gia đình.";
            return RedirectToAction(nameof(Details), new { id = disbursementId });
        }

        if (csvFile.Length > 2 * 1024 * 1024 ||
            !string.Equals(Path.GetExtension(csvFile.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Chỉ chấp nhận tệp .csv dung lượng tối đa 2 MB.";
            return RedirectToAction(nameof(Details), new { id = disbursementId });
        }

        await using var stream = csvFile.OpenReadStream();
        var (success, count, error) = await charityService.ImportHouseholdCsvAsync(disbursementId, stream);
        TempData[success ? "Success" : "Error"] = success
            ? $"Đã import thành công {count} hộ gia đình vào đợt giải ngân."
            : error;

        return RedirectToAction(nameof(Details), new { id = disbursementId });
    }

    [HttpGet]
    public IActionResult DownloadHouseholdCsvTemplate()
    {
        var sb = new StringBuilder();
        sb.AppendLine("IdentityCode,FullNameOrUnit,Province,Ward,HamletOrAddress,HouseholdSize,CashAmount,InKindItem,InKindValue,SupportCategory");
        sb.AppendLine("HN-NA-02001,\"Hộ ông Nguyễn Văn Mẫu\",\"Nghệ An\",\"Xã Mường Xén\",\"Bản 1\",4,500000,\"10kg gạo\",200000,\"Cứu trợ khẩn cấp\"");
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "mau-import-ho-gia-dinh.csv");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveHouseholdAid(int disbursementId, int itemId)
    {
        var (success, error) = await charityService.RemoveHouseholdAidAsync(disbursementId, itemId);
        TempData[success ? "Success" : "Error"] = success
            ? "Đã xóa hộ khỏi đợt giải ngân."
            : error;

        return RedirectToAction(nameof(Details), new { id = disbursementId });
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
        TempData["Success"] = "Đã lập phiếu đề xuất giải ngân. Bạn có thể kê chi tiết từng hộ gia đình bên dưới.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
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
