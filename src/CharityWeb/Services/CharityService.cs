using System.Data;
using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Services;

public class CharityService(CharityDbContext db)
{
    public async Task<(bool Success, Donation? Donation, string? Error)> CreateDonationAsync(
        CreateDonationInput input, int? currentUserId)
    {
        var campaign = await db.Campaigns.FirstOrDefaultAsync(c => c.Id == input.CampaignId);
        if (campaign is null)
            return (false, null, "Không tìm thấy chiến dịch.");

        if (!campaign.IsAcceptingDonations)
            return (false, null, "Chiến dịch đã đóng hoặc hết thời hạn tiếp nhận quyên góp theo quy định.");

        var isCorporate = string.Equals(input.DonorType, "Corporate", StringComparison.OrdinalIgnoreCase);
        if (isCorporate && string.IsNullOrWhiteSpace(input.TaxCode))
            return (false, null, "Doanh nghiệp/Tập đoàn bắt buộc nhập Mã số thuế để xuất chứng từ.");

        if (input.PledgeId.HasValue)
        {
            var pledgeExists = await db.Pledges.AnyAsync(p =>
                p.Id == input.PledgeId.Value && p.CampaignId == campaign.Id && p.Status != "Cancelled");
            if (!pledgeExists)
                return (false, null, "Cam kết tài trợ không hợp lệ cho chiến dịch này.");
        }

        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var transferCode = $"{campaign.Code} {suffix}";

        var donation = new Donation
        {
            CampaignId = campaign.Id,
            PledgeId = isCorporate ? input.PledgeId : null,
            UserId = currentUserId,
            DonorType = isCorporate ? "Corporate" : "Individual",
            DonorName = input.DonorName.Trim(),
            TaxCode = isCorporate ? input.TaxCode!.Trim() : null,
            CompanyAddress = isCorporate && !string.IsNullOrWhiteSpace(input.CompanyAddress) ? input.CompanyAddress.Trim() : null,
            DonorEmail = string.IsNullOrWhiteSpace(input.DonorEmail) ? null : input.DonorEmail.Trim(),
            IsAnonymous = !isCorporate && input.IsAnonymous,
            Amount = input.Amount,
            PaymentMethod = input.PaymentMethod is "CorporateUNC" or "Cash" or "VietQR"
                ? input.PaymentMethod
                : "VietQR",
            TransferCode = transferCode,
            Status = "Pending",
            CreatedAt = DateTime.Now
        };

        db.Donations.Add(donation);
        await db.SaveChangesAsync();
        return (true, donation, null);
    }

    public async Task<(bool Success, string? Error)> ConfirmDonationAsync(int donationId, string? bankRefId)
    {
        var donation = await db.Donations.FirstOrDefaultAsync(d => d.Id == donationId);
        if (donation is null)
            return (false, "Không tìm thấy giao dịch.");

        if (donation.Status == "Confirmed")
            return (false, "Giao dịch này đã được xác nhận trước đó.");

        donation.Status = "Confirmed";
        donation.PaidAt = DateTime.Now;
        donation.BankRefId = string.IsNullOrWhiteSpace(bankRefId)
            ? $"SIM-{DateTime.Now:yyyyMMddHHmmss}"
            : bankRefId.Trim();

        await db.SaveChangesAsync();

        if (donation.PledgeId.HasValue)
        {
            var pledge = await db.Pledges.FirstOrDefaultAsync(p => p.Id == donation.PledgeId.Value);
            if (pledge is not null)
            {
                var totalPaid = await db.Donations
                    .Where(d => d.PledgeId == pledge.Id && d.Status == "Confirmed")
                    .SumAsync(d => d.Amount);
                pledge.Status = totalPaid >= pledge.PledgedAmount ? "Fulfilled" : "PartiallyFulfilled";
                await db.SaveChangesAsync();
            }
        }

        return (true, null);
    }

    public async Task<(bool Success, string? Error)> ApproveAndDisburseAsync(int disbursementId, int approverId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var disbursement = await db.Disbursements.FirstOrDefaultAsync(d => d.Id == disbursementId);
        if (disbursement is null)
            return (false, "Không tìm thấy phiếu giải ngân.");

        if (disbursement.Status == "Disbursed")
            return (false, "Phiếu chi này đã được giải ngân.");

        if (disbursement.CreatedBy == approverId)
            return (false, "Vi phạm nguyên tắc kiểm soát chéo: Người lập phiếu chi không được tự duyệt chi.");

        var totalConfirmed = await db.Donations
            .Where(d => d.CampaignId == disbursement.CampaignId && d.Status == "Confirmed")
            .SumAsync(d => (long?)d.Amount) ?? 0;

        var totalDisbursed = await db.Disbursements
            .Where(d => d.CampaignId == disbursement.CampaignId && d.Status == "Disbursed")
            .SumAsync(d => (long?)d.Amount) ?? 0;

        var remaining = totalConfirmed - totalDisbursed;
        if (disbursement.Amount > remaining)
            return (false, $"Số dư tồn quỹ hiện tại ({remaining:N0} VNĐ) không đủ để giải ngân khoản {disbursement.Amount:N0} VNĐ.");

        disbursement.ApprovedBy = approverId;
        disbursement.Status = "Disbursed";
        disbursement.DisbursedAt = DateTime.Now;

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (true, null);
    }

    public static string BuildVietQrUrl(Campaign campaign, long amount, string transferCode)
    {
        var bank = Uri.EscapeDataString(campaign.BankCode);
        var acc = Uri.EscapeDataString(campaign.BankAccountNo);
        var info = Uri.EscapeDataString(transferCode);
        var accName = Uri.EscapeDataString(campaign.BankAccountName);
        return $"https://img.vietqr.io/image/{bank}-{acc}-compact2.png?amount={amount}&addInfo={info}&accountName={accName}";
    }

    public static string MaskIdentityCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "-";
        var trimmed = code.Trim();
        if (trimmed.Length <= 4) return "***";
        return new string('*', Math.Min(6, trimmed.Length - 4)) + trimmed[^4..];
    }

    public async Task<(bool Success, string? Error)> AddHouseholdAidAsync(
        int disbursementId, HouseholdDisbursement input)
    {
        var disbursement = await db.Disbursements.FirstOrDefaultAsync(d => d.Id == disbursementId);
        if (disbursement is null)
            return (false, "Không tìm thấy phiếu giải ngân.");
        if (disbursement.Status != "Draft")
            return (false, "Chỉ được phân bổ hộ khi phiếu giải ngân đang ở trạng thái Draft.");

        var beneficiary = await db.Beneficiaries.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == input.BeneficiaryId);
        if (beneficiary is null || beneficiary.BeneficiaryType != "Household")
            return (false, "Đối tượng được chọn không phải là Hộ gia đình hợp lệ.");

        if (input.CashAmount <= 0 && input.InKindValue <= 0)
            return (false, "Phải nhập số tiền mặt hoặc giá trị hiện vật lớn hơn 0.");

        var duplicate = await db.HouseholdDisbursements
            .AnyAsync(h => h.DisbursementId == disbursementId && h.BeneficiaryId == input.BeneficiaryId);
        if (duplicate)
            return (false, $"Hộ \"{beneficiary.FullNameOrUnit}\" đã có trong danh sách đợt giải ngân này.");

        var currentCashSum = await db.HouseholdDisbursements
            .Where(h => h.DisbursementId == disbursementId)
            .SumAsync(h => (long?)h.CashAmount) ?? 0;

        if (currentCashSum + input.CashAmount > disbursement.Amount)
        {
            var remain = disbursement.Amount - currentCashSum;
            return (false, $"Tổng tiền phân bổ cho các hộ vượt quá số tiền phiếu chi (còn lại có thể phân bổ: {remain:N0} VNĐ).");
        }

        input.Id = 0;
        input.DisbursementId = disbursementId;
        input.SupportCategory = string.IsNullOrWhiteSpace(input.SupportCategory) ? "Cứu trợ khẩn cấp" : input.SupportCategory.Trim();
        input.InKindItem = string.IsNullOrWhiteSpace(input.InKindItem) ? null : input.InKindItem.Trim();
        input.DeliveredAt ??= DateTime.Now;
        input.CreatedAt = DateTime.Now;

        db.HouseholdDisbursements.Add(input);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Success, int ImportedCount, string? Error)> ImportHouseholdCsvAsync(
        int disbursementId, Stream csvStream)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var disbursement = await db.Disbursements.FirstOrDefaultAsync(d => d.Id == disbursementId);
        if (disbursement is null)
            return (false, 0, "Không tìm thấy phiếu giải ngân.");
        if (disbursement.Status != "Draft")
            return (false, 0, "Chỉ được import danh sách hộ khi phiếu giải ngân ở trạng thái Draft.");

        using var reader = new StreamReader(csvStream);
        var existingBenIds = (await db.HouseholdDisbursements
            .Where(h => h.DisbursementId == disbursementId)
            .Select(h => h.BeneficiaryId)
            .ToListAsync()).ToHashSet();

        long runningCash = await db.HouseholdDisbursements
            .Where(h => h.DisbursementId == disbursementId)
            .SumAsync(h => (long?)h.CashAmount) ?? 0;

        int lineNo = 0;
        int imported = 0;
        while (await reader.ReadLineAsync() is { } rawLine)
        {
            lineNo++;
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            var cols = ParseCsvRow(line);
            if (lineNo == 1 && (cols[0].Contains("IdentityCode", StringComparison.OrdinalIgnoreCase)
                || cols[0].Contains("MaDinhDanh", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (cols.Count < 7)
                return (false, 0, $"Dòng {lineNo}: Thiếu cột dữ liệu (cần tối thiểu 7 cột theo file mẫu).");

            var identityCode = cols[0].Trim();
            var fullName = cols[1].Trim();
            var province = cols[2].Trim();
            var ward = cols[3].Trim();
            var hamlet = cols[4].Trim();
            _ = int.TryParse(cols[5].Trim(), out var householdSize);

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(province))
                return (false, 0, $"Dòng {lineNo}: Thiếu Tên chủ hộ hoặc Tỉnh/Thành.");

            if (!long.TryParse(cols[6].Trim(), out var cashAmount) || cashAmount < 0)
                return (false, 0, $"Dòng {lineNo}: Số tiền mặt không hợp lệ.");

            var inKindItem = cols.Count > 7 ? cols[7].Trim() : string.Empty;
            long inKindValue = 0;
            if (cols.Count > 8 && !string.IsNullOrWhiteSpace(cols[8]) && (!long.TryParse(cols[8].Trim(), out inKindValue) || inKindValue < 0))
                return (false, 0, $"Dòng {lineNo}: Giá trị hiện vật không hợp lệ.");

            var category = cols.Count > 9 && !string.IsNullOrWhiteSpace(cols[9])
                ? cols[9].Trim()
                : "Cứu trợ khẩn cấp";

            if (cashAmount <= 0 && inKindValue <= 0)
                return (false, 0, $"Dòng {lineNo}: Tiền mặt hoặc giá trị hiện vật phải lớn hơn 0.");

            if (runningCash + cashAmount > disbursement.Amount)
                return (false, 0, $"Dòng {lineNo}: Tổng tiền chia cho các hộ vượt quá số tiền phiếu chi ({disbursement.Amount:N0} VNĐ).");

            Beneficiary? beneficiary = null;
            if (!string.IsNullOrWhiteSpace(identityCode))
            {
                beneficiary = await db.Beneficiaries
                    .FirstOrDefaultAsync(b => b.IdentityCode == identityCode);
            }

            if (beneficiary is null)
            {
                beneficiary = new Beneficiary
                {
                    BeneficiaryType = "Household",
                    FullNameOrUnit = fullName,
                    Province = province,
                    Ward = string.IsNullOrWhiteSpace(ward) ? null : ward,
                    HamletOrAddress = string.IsNullOrWhiteSpace(hamlet) ? null : hamlet,
                    HouseholdSize = householdSize > 0 ? householdSize : null,
                    IdentityCode = string.IsNullOrWhiteSpace(identityCode) ? null : identityCode,
                    CreatedAt = DateTime.Now
                };
                db.Beneficiaries.Add(beneficiary);
                await db.SaveChangesAsync();
            }
            else if (beneficiary.BeneficiaryType != "Household")
            {
                return (false, 0, $"Dòng {lineNo}: Mã định danh \"{identityCode}\" thuộc về đơn vị hành chính, không phải Hộ gia đình.");
            }

            if (!existingBenIds.Add(beneficiary.Id))
                return (false, 0, $"Dòng {lineNo}: Hộ \"{beneficiary.FullNameOrUnit}\" bị trùng trong cùng đợt giải ngân.");

            db.HouseholdDisbursements.Add(new HouseholdDisbursement
            {
                DisbursementId = disbursementId,
                BeneficiaryId = beneficiary.Id,
                CashAmount = cashAmount,
                InKindItem = string.IsNullOrWhiteSpace(inKindItem) ? null : inKindItem,
                InKindValue = inKindValue,
                SupportCategory = category,
                DeliveredAt = DateTime.Now,
                IsConfirmedReceived = true,
                CreatedAt = DateTime.Now
            });

            runningCash += cashAmount;
            imported++;
        }

        if (imported == 0)
            return (false, 0, "File CSV không có dòng dữ liệu hộ gia đình nào.");

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (true, imported, null);
    }

    public async Task<(bool Success, string? Error)> RemoveHouseholdAidAsync(int disbursementId, int itemId)
    {
        var item = await db.HouseholdDisbursements
            .Include(h => h.Disbursement)
            .FirstOrDefaultAsync(h => h.Id == itemId && h.DisbursementId == disbursementId);

        if (item is null)
            return (false, "Không tìm thấy dòng phân bổ hộ.");
        if (item.Disbursement?.Status != "Draft")
            return (false, "Không thể xóa dữ liệu hộ thuộc phiếu đã giải ngân.");

        db.HouseholdDisbursements.Remove(item);
        await db.SaveChangesAsync();
        return (true, null);
    }

    private static List<string> ParseCsvRow(string line)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        result.Add(current.ToString());
        return result;
    }
}
