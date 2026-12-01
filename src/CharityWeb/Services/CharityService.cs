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
}
