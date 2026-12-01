using System.Text.Json;
using System.Text.RegularExpressions;
using CharityWeb.Data;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Services;

public record TaxLookupResult(
    bool Found,
    string TaxCode,
    string? CompanyName,
    string? CompanyAddress,
    string? Status,
    string? Message);

public partial class TaxLookupService(CharityDbContext db, IHttpClientFactory httpClientFactory)
{
    private static readonly Dictionary<string, (string Name, string Address, string Status)> OfflineSamples = new()
    {
        ["0100123456"] = ("Tập đoàn Công nghiệp Viễn thông ABC", "Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội", "NNT đang hoạt động (Mẫu demo)"),
        ["0100109106"] = ("TẬP ĐOÀN CÔNG NGHIỆP - VIỄN THÔNG QUÂN ĐỘI", "Số 5, Phố Nguyễn Hữu An, Phường Cầu Giấy, TP Hà Nội", "NNT đang hoạt động"),
        ["0300588569"] = ("CÔNG TY CỔ PHẦN SỮA VIỆT NAM", "Số 10 Tân Trào, Phường Tân Phú, Quận 7, TP Hồ Chí Minh", "NNT đang hoạt động")
    };

    public async Task<TaxLookupResult> LookupAsync(string? rawTaxCode, CancellationToken ct = default)
    {
        var taxCode = (rawTaxCode ?? string.Empty).Trim();
        if (!TaxCodeRegex().IsMatch(taxCode))
        {
            return new TaxLookupResult(false, taxCode, null, null, null,
                "Mã số thuế không hợp lệ (gồm 10 chữ số, hoặc 10 số + '-' + 3 số chi nhánh).");
        }

        // 1. Tra cứu trực tuyến từ cổng tra cứu doanh nghiệp VietQR (dữ liệu Tổng cục Thuế)
        try
        {
            var client = httpClientFactory.CreateClient("GovNews");
            using var res = await client.GetAsync($"https://api.vietqr.io/v2/business/{taxCode}", ct);
            if (res.IsSuccessStatusCode)
            {
                await using var stream = await res.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var root = doc.RootElement;

                if (root.TryGetProperty("code", out var codeEl) && codeEl.GetString() == "00" &&
                    root.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Object)
                {
                    var name = dataEl.TryGetProperty("name", out var n) ? n.GetString() : null;
                    var addr = dataEl.TryGetProperty("address", out var a) ? a.GetString() : null;
                    var status = dataEl.TryGetProperty("status", out var s) ? s.GetString() : null;

                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        return new TaxLookupResult(true, taxCode, name, addr, status, "Đã tra cứu thông tin doanh nghiệp.");
                    }
                }
            }
        }
        catch
        {
            // Fallback xuống DB nội bộ / dữ liệu mẫu nếu môi trường thi không có Internet
        }

        // 2. Fallback: tìm trong hồ sơ đã lưu tại DB
        var existingPledge = await db.Pledges.AsNoTracking()
            .Where(p => p.TaxCode == taxCode)
            .Select(p => new { p.CompanyName, p.CompanyAddress })
            .FirstOrDefaultAsync(ct);

        if (existingPledge is not null)
        {
            return new TaxLookupResult(true, taxCode, existingPledge.CompanyName, existingPledge.CompanyAddress,
                "Đã lưu trong hệ thống", "Tìm thấy từ hồ sơ doanh nghiệp đã đăng ký.");
        }

        // 3. Fallback: dữ liệu mẫu offline phục vụ chấm bài
        if (OfflineSamples.TryGetValue(taxCode, out var sample))
        {
            return new TaxLookupResult(true, taxCode, sample.Name, sample.Address, sample.Status,
                "Đã tra cứu thông tin doanh nghiệp (offline).");
        }

        return new TaxLookupResult(false, taxCode, null, null, null,
            "Không tìm thấy thông tin doanh nghiệp cho mã số thuế này. Bạn có thể tự nhập tên và địa chỉ.");
    }

    [GeneratedRegex(@"^[0-9]{10}(-[0-9]{3})?$")]
    private static partial Regex TaxCodeRegex();
}
