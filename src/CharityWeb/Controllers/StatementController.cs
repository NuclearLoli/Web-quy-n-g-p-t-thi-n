using System.Text;
using CharityWeb.Data;
using CharityWeb.Models;
using CharityWeb.Services;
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
    public async Task<IActionResult> Households(int? campaignId, string? province, string? q)
    {
        var vm = await BuildHouseholdStatementAsync(campaignId, province, q);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Household(int id)
    {
        var ben = await db.Beneficiaries
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id && b.BeneficiaryType == "Household");

        if (ben is null)
            return NotFound();

        var rows = await db.HouseholdDisbursements
            .AsNoTracking()
            .Include(h => h.Disbursement).ThenInclude(d => d!.Campaign)
            .Where(h => h.BeneficiaryId == id && h.Disbursement!.Status == "Disbursed")
            .OrderByDescending(h => h.DeliveredAt ?? h.Disbursement!.DisbursedAt)
            .Select(h => new HouseholdStatementItemDto
            {
                Id = h.Id,
                BeneficiaryId = ben.Id,
                DisbursementId = h.DisbursementId,
                CampaignCode = h.Disbursement!.Campaign!.Code,
                CampaignTitle = h.Disbursement.Campaign.Title,
                HouseholdName = ben.FullNameOrUnit,
                MaskedIdentityCode = CharityService.MaskIdentityCode(ben.IdentityCode),
                Province = ben.Province,
                Ward = ben.Ward,
                HamletOrAddress = ben.HamletOrAddress,
                HouseholdSize = ben.HouseholdSize,
                CashAmount = h.CashAmount,
                InKindItem = h.InKindItem,
                InKindValue = h.InKindValue,
                SupportCategory = h.SupportCategory,
                DeliveredAt = h.DeliveredAt ?? h.Disbursement.DisbursedAt,
                ProofPhotoUrl = h.ProofPhotoUrl ?? h.Disbursement.ProofImageUrl,
                IsConfirmedReceived = h.IsConfirmedReceived
            })
            .ToListAsync();

        var vm = new HouseholdDetailViewModel
        {
            BeneficiaryId = ben.Id,
            HouseholdName = ben.FullNameOrUnit,
            MaskedIdentityCode = CharityService.MaskIdentityCode(ben.IdentityCode),
            Province = ben.Province,
            Ward = ben.Ward,
            HamletOrAddress = ben.HamletOrAddress,
            HouseholdSize = ben.HouseholdSize,
            TotalCashReceived = rows.Sum(x => x.CashAmount),
            TotalInKindValueReceived = rows.Sum(x => x.InKindValue),
            History = rows
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportHouseholdsCsv(int? campaignId, string? province, string? q)
    {
        var vm = await BuildHouseholdStatementAsync(campaignId, province, q);
        var sb = new StringBuilder();
        sb.AppendLine("MaChienDich,HoGiaDinh,MaDinhDanhChe,TinhThanh,XaPhuong,ThonBan,HangMuc,TienMatVND,HienVat,GiaTriHienVatVND,NgayNhan");

        foreach (var h in vm.Items)
        {
            sb.AppendLine(
                $"\"{EscapeCsv(h.CampaignCode)}\",\"{EscapeCsv(h.HouseholdName)}\",\"{EscapeCsv(h.MaskedIdentityCode)}\",\"{EscapeCsv(h.Province)}\",\"{EscapeCsv(h.Ward ?? "")}\",\"{EscapeCsv(h.HamletOrAddress ?? "")}\",\"{EscapeCsv(h.SupportCategory)}\",{h.CashAmount},\"{EscapeCsv(h.InKindItem ?? "")}\",{h.InKindValue},\"{h.DeliveredAt:yyyy-MM-dd HH:mm}\"");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"sao-ke-ho-gia-dinh-{DateTime.Now:yyyyMMdd}.csv");
    }

    private async Task<HouseholdStatementIndexViewModel> BuildHouseholdStatementAsync(
        int? campaignId, string? province, string? q)
    {
        var baseQuery = db.HouseholdDisbursements
            .AsNoTracking()
            .Include(h => h.Beneficiary)
            .Include(h => h.Disbursement).ThenInclude(d => d!.Campaign)
            .Where(h => h.Disbursement!.Status == "Disbursed" && h.Beneficiary!.BeneficiaryType == "Household")
            .AsQueryable();

        if (campaignId.HasValue)
            baseQuery = baseQuery.Where(h => h.Disbursement!.CampaignId == campaignId.Value);

        if (!string.IsNullOrWhiteSpace(province))
            baseQuery = baseQuery.Where(h => h.Beneficiary!.Province == province);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            baseQuery = baseQuery.Where(h =>
                h.Beneficiary!.FullNameOrUnit.Contains(term) ||
                (h.Beneficiary.Ward != null && h.Beneficiary.Ward.Contains(term)) ||
                (h.Beneficiary.HamletOrAddress != null && h.Beneficiary.HamletOrAddress.Contains(term)) ||
                h.SupportCategory.Contains(term) ||
                h.Disbursement!.Campaign!.Code.Contains(term));
        }

        var rawItems = await baseQuery
            .OrderByDescending(h => h.DeliveredAt ?? h.Disbursement!.DisbursedAt)
            .Select(h => new
            {
                h.Id,
                h.BeneficiaryId,
                h.DisbursementId,
                CampaignCode = h.Disbursement!.Campaign!.Code,
                CampaignTitle = h.Disbursement.Campaign.Title,
                h.Beneficiary!.FullNameOrUnit,
                h.Beneficiary.IdentityCode,
                h.Beneficiary.Province,
                h.Beneficiary.Ward,
                h.Beneficiary.HamletOrAddress,
                h.Beneficiary.HouseholdSize,
                h.CashAmount,
                h.InKindItem,
                h.InKindValue,
                h.SupportCategory,
                DeliveredAt = h.DeliveredAt ?? h.Disbursement.DisbursedAt,
                ProofPhotoUrl = h.ProofPhotoUrl ?? h.Disbursement.ProofImageUrl,
                h.IsConfirmedReceived
            })
            .ToListAsync();

        var items = rawItems.Select(x => new HouseholdStatementItemDto
        {
            Id = x.Id,
            BeneficiaryId = x.BeneficiaryId,
            DisbursementId = x.DisbursementId,
            CampaignCode = x.CampaignCode,
            CampaignTitle = x.CampaignTitle,
            HouseholdName = x.FullNameOrUnit,
            MaskedIdentityCode = CharityService.MaskIdentityCode(x.IdentityCode),
            Province = x.Province,
            Ward = x.Ward,
            HamletOrAddress = x.HamletOrAddress,
            HouseholdSize = x.HouseholdSize,
            CashAmount = x.CashAmount,
            InKindItem = x.InKindItem,
            InKindValue = x.InKindValue,
            SupportCategory = x.SupportCategory,
            DeliveredAt = x.DeliveredAt,
            ProofPhotoUrl = x.ProofPhotoUrl,
            IsConfirmedReceived = x.IsConfirmedReceived
        }).ToList();

        var provinces = await db.Beneficiaries
            .AsNoTracking()
            .Where(b => b.BeneficiaryType == "Household")
            .Select(b => b.Province)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync();

        return new HouseholdStatementIndexViewModel
        {
            CampaignId = campaignId,
            Province = province,
            Query = q,
            Campaigns = await db.Campaigns.AsNoTracking().OrderBy(c => c.Title).ToListAsync(),
            Provinces = provinces,
            Items = items,
            DistinctHouseholdCount = items.Select(x => x.BeneficiaryId).Distinct().Count(),
            TotalCashSupported = items.Sum(x => x.CashAmount),
            TotalInKindValueSupported = items.Sum(x => x.InKindValue)
        };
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

        var rawDisbursements = await disbQuery
            .OrderByDescending(x => x.DisbursedAt)
            .Select(x => new
            {
                x.Id,
                CampaignCode = x.Campaign!.Code,
                x.Beneficiary!.BeneficiaryType,
                x.Beneficiary.FullNameOrUnit,
                x.Beneficiary.IdentityCode,
                x.Beneficiary.Province,
                x.Amount,
                x.Purpose,
                x.ProofImageUrl,
                x.DisbursedAt
            })
            .ToListAsync();

        var disbursements = rawDisbursements.Select(x => new PublicDisbursementDto
        {
            Id = x.Id,
            CampaignCode = x.CampaignCode,
            RecipientDisplay = x.BeneficiaryType == "LocalAuthority"
                ? x.FullNameOrUnit
                : $"{x.FullNameOrUnit} ({CharityService.MaskIdentityCode(x.IdentityCode)})",
            Province = x.Province,
            Amount = x.Amount,
            Purpose = x.Purpose,
            ProofImageUrl = x.ProofImageUrl,
            DisbursedAt = x.DisbursedAt
        }).ToList();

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
