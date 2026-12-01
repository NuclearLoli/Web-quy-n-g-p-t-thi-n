namespace CharityWeb.Services;

public static class FileUploadHelper
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".pdf"
    };

    public static async Task<(bool Success, string? RelativeUrl, string? Error)> SaveProofAsync(
        IFormFile? file, string webRootPath)
    {
        if (file is null || file.Length == 0)
            return (true, null, null);

        if (file.Length > MaxFileSizeBytes)
            return (false, null, "Tệp chứng từ không được vượt quá 5 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            return (false, null, "Chỉ chấp nhận tệp ảnh (.jpg, .jpeg, .png) hoặc tài liệu .pdf.");

        await using var stream = file.OpenReadStream();
        var header = new byte[8];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length));
        if (!HasValidMagicBytes(ext, header.AsSpan(0, read)))
            return (false, null, "Nội dung tệp không khớp với định dạng cho phép.");

        var uploadDir = Path.Combine(webRootPath, "uploads", "proofs");
        Directory.CreateDirectory(uploadDir);

        var safeFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadDir, safeFileName);

        stream.Position = 0;
        await using var output = File.Create(fullPath);
        await stream.CopyToAsync(output);

        return (true, $"/uploads/proofs/{safeFileName}", null);
    }

    private static bool HasValidMagicBytes(string ext, ReadOnlySpan<byte> header)
    {
        return ext.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            ".pdf" => header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46,
            _ => false
        };
    }
}
