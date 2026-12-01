using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CharityWeb.Data;
using CharityWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Services;

public partial class GovNewsService(CharityDbContext db, IHttpClientFactory httpClientFactory)
{
    private const string GovRssEndpoint =
        "https://news.google.com/rss/search?q=(site:baochinhphu.vn+OR+site:chinhphu.vn)+(c%E1%BB%A9u+tr%E1%BB%A3+OR+t%E1%BB%AB+thi%E1%BB%87n+OR+an+sinh+OR+nh%C3%A0+t%E1%BA%A1m)&hl=vi&gl=VN&ceid=VN:vi";

    public async Task<(bool Success, int AddedCount, string Message)> SyncFromGovernmentFeedsAsync(
        CancellationToken ct = default)
    {
        try
        {
            var client = httpClientFactory.CreateClient("GovNews");
            using var response = await client.GetAsync(GovRssEndpoint, ct);
            response.EnsureSuccessStatusCode();

            var xmlText = await response.Content.ReadAsStringAsync(ct);
            var doc = XDocument.Parse(xmlText);
            var items = doc.Descendants("item").Take(10).ToList();

            if (items.Count == 0)
                return (true, 0, "Không có bài báo mới nào từ nguồn Chính phủ.");

            var existingUrls = (await db.GovArticles.Select(a => a.SourceUrl).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var added = 0;
            foreach (var item in items)
            {
                var rawTitle = item.Element("title")?.Value?.Trim();
                var link = item.Element("link")?.Value?.Trim();
                if (string.IsNullOrWhiteSpace(rawTitle) || string.IsNullOrWhiteSpace(link))
                    continue;

                if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                    continue;

                if (existingUrls.Contains(link))
                    continue;

                var sourceEl = item.Element("source");
                var sourceLabel = sourceEl?.Value?.Trim();
                var sourceName = string.IsNullOrWhiteSpace(sourceLabel)
                    ? "Báo Điện tử Chính phủ (baochinhphu.vn)"
                    : $"Trang Chính phủ ({sourceLabel})";

                var cleanTitle = rawTitle
                    .Replace(" - baochinhphu.vn", "", StringComparison.OrdinalIgnoreCase)
                    .Replace(" - chinhphu.vn", "", StringComparison.OrdinalIgnoreCase)
                    .Trim();

                var rawDesc = item.Element("description")?.Value ?? string.Empty;
                var plainSummary = StripHtml(WebUtility.HtmlDecode(rawDesc)).Trim();
                if (plainSummary.Length > 750)
                    plainSummary = plainSummary[..747] + "...";

                var pubDate = DateTime.Now;
                if (DateTimeOffset.TryParse(item.Element("pubDate")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                    pubDate = parsedDate.LocalDateTime;

                var thumbUrl = ExtractThumbnailUrl(item) ?? "/images/news/news-gov.svg";

                db.GovArticles.Add(new GovArticle
                {
                    Title = cleanTitle.Length > 350 ? cleanTitle[..347] + "..." : cleanTitle,
                    Summary = string.IsNullOrWhiteSpace(plainSummary) ? cleanTitle : plainSummary,
                    ImageUrl = thumbUrl,
                    SourceName = sourceName,
                    SourceUrl = link,
                    Category = "Tin từ trang Chính phủ",
                    PublishedAt = pubDate,
                    FetchedAt = DateTime.Now
                });

                existingUrls.Add(link);
                added++;
            }

            if (added > 0)
                await db.SaveChangesAsync(ct);

            return (true, added, added > 0
                ? $"Đã cập nhật thêm {added} bài báo mới từ trang Chính phủ."
                : "Dữ liệu tin Chính phủ đã là mới nhất.");
        }
        catch (Exception ex)
        {
            return (false, 0, $"Không thể kết nối nguồn tin Chính phủ lúc này ({ex.GetType().Name}). Đang hiển thị tin đã lưu.");
        }
    }

    private static string? ExtractThumbnailUrl(XElement item)
    {
        XNamespace media = "http://search.yahoo.com/mrss/";
        var candidate = item.Element(media + "content")?.Attribute("url")?.Value
            ?? item.Element("enclosure")?.Attribute("url")?.Value;

        if (!string.IsNullOrWhiteSpace(candidate) &&
            Uri.TryCreate(candidate, UriKind.Absolute, out var u) &&
            (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
        {
            return candidate;
        }
        return null;
    }

    private static string StripHtml(string input) =>
        HtmlTagRegex().Replace(input, " ").Replace("  ", " ");

    [GeneratedRegex("<.*?>", RegexOptions.Singleline)]
    private static partial Regex HtmlTagRegex();
}
