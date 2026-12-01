using System.Text;
using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Controllers;

public class StatementController(CharityDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? campaignId, string? q, string? donorType, DateTime? fromDate, DateTime? toDate)
    {
        var vm = await BuildStatementAsync(campaignId, q, donorType, fromDate, toDate);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(int? campaignId, string? q, string? donorType, DateTime? fromDate, DateTime? toDate)
    {
        var vm = await BuildStatementAsync(campaignId, q, donorType, fromDate, toDate);
        var sb = new StringBuilder();
        sb.AppendLine("MaChienDich,MaGiaoDich,LoaiNhaHaoTam,TenHienThi,SoTienVND,PhuongThuc,ThoiGianXacNhan");

        foreach (var d in vm.Donations)
        {
            sb.AppendLine(
                $"\"{EscapeCsv(d.CampaignCode)}\",\"{EscapeCsv(d.TransferCode)}\",\"{EscapeCsv(d.DonorType)}\",\"{EscapeCsv(d.DisplayName)}\",{d.Amount},\"{EscapeCsv(d.PaymentMethod)}\",\"{d.PaidAt:yyyy-MM-dd HH:mm:ss}\"");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"sao-ke-cong-khai-{DateTime.Now:yyyyMMdd}.csv");
    }

    private async Task<StatementIndexViewModel> BuildStatementAsync(
        int? campaignId, string? q, string? donorType, DateTime? fromDate, DateTime? toDate)
    {
        var donQuery = db.Donations
            .AsNoTracking()
            .Include(d => d.Campaign)
            .Where(d => d.Status == "Confirmed")
            .AsQueryable();

        var disbQuery = db.Disbursements
            .AsNoTracking()
            .Include(x => x.Campaign)
            .Include(x => x.Beneficiary)
            .Where(x => x.Status == "Disbursed")
            .AsQueryable();

        if (campaignId.HasValue)
        {
            donQuery = donQuery.Where(d => d.CampaignId == campaignId.Value);
            disbQuery = disbQuery.Where(x => x.CampaignId == campaignId.Value);
        }

        if (!string.IsNullOrWhiteSpace(donorType))
            donQuery = donQuery.Where(d => d.DonorType == donorType);

        if (fromDate.HasValue)
        {
            donQuery = donQuery.Where(d => d.PaidAt >= fromDate.Value);
            disbQuery = disbQuery.Where(x => x.DisbursedAt >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.Date.AddDays(1).AddTicks(-1);
            donQuery = donQuery.Where(d => d.PaidAt <= end);
            disbQuery = disbQuery.Where(x => x.DisbursedAt <= end);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            donQuery = donQuery.Where(d =>
                d.TransferCode.Contains(term) ||
                (!d.IsAnonymous && d.DonorName.Contains(term)) ||
                d.Campaign!.Code.Contains(term));

            disbQuery = disbQuery.Where(x =>
                x.Purpose.Contains(term) ||
                x.Beneficiary!.Province.Contains(term) ||
                x.Campaign!.Code.Contains(term));
        }

        var donations = await donQuery
            .OrderByDescending(d => d.PaidAt)
            .Select(d => new PublicDonationDto
            {
                Id = d.Id,
                CampaignCode = d.Campaign!.Code,
                CampaignTitle = d.Campaign.Title,
                DonorType = d.DonorType,
                DisplayName = d.IsAnonymous ? "Nhà hảo tâm ẩn danh" : d.DonorName,
                Amount = d.Amount,
                PaymentMethod = d.PaymentMethod,
                TransferCode = d.TransferCode,
                PaidAt = d.PaidAt
            })
            .ToListAsync();

        var disbursements = await disbQuery
            .OrderByDescending(x => x.DisbursedAt)
            .Select(x => new PublicDisbursementDto
            {
                Id = x.Id,
                CampaignCode = x.Campaign!.Code,
                RecipientDisplay = x.Beneficiary!.BeneficiaryType == "LocalAuthority"
                    ? x.Beneficiary.FullNameOrUnit
                    : $"Hộ dân tại {x.Beneficiary.Ward}, {x.Beneficiary.Province}",
                Province = x.Beneficiary.Province,
                Amount = x.Amount,
                Purpose = x.Purpose,
                ProofImageUrl = x.ProofImageUrl,
                DisbursedAt = x.DisbursedAt
            })
            .ToListAsync();

        return new StatementIndexViewModel
        {
            CampaignId = campaignId,
            Query = q,
            DonorType = donorType,
            FromDate = fromDate,
            ToDate = toDate,
            Campaigns = await db.Campaigns.AsNoTracking().OrderBy(c => c.Title).ToListAsync(),
            Donations = donations,
            Disbursements = disbursements,
            FilteredDonationTotal = donations.Sum(x => x.Amount),
            FilteredDisbursementTotal = disbursements.Sum(x => x.Amount)
        };
    }

    private static string EscapeCsv(string value)
    {
        var safe = value.Replace("\"", "\"\"");
        // Chống CSV Formula Injection khi mở bằng Excel
        if (safe.StartsWith('=') || safe.StartsWith('+') || safe.StartsWith('-') || safe.StartsWith('@'))
            safe = "'" + safe;
        return safe;
    }
}
