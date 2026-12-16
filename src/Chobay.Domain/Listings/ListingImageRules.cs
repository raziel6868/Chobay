using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

/// <summary>
/// Quy tắc kiểm tra tệp ảnh sản phẩm tải lên cục bộ (theo chuẩn OWASP: giới hạn dung lượng, allowlist đuôi tệp và magic bytes).
/// </summary>
public static class ListingImageRules
{
    public const int MaxImagesPerListing = 5;
    public const int MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    public static string ValidateAndNormalizeExtension(string? fileName, ReadOnlySpan<byte> header, long fileLength)
    {
        if (fileLength <= 0 || fileLength > MaxFileSizeBytes)
            throw new DomainException("image.invalid_size", "Mỗi ảnh phải có dung lượng từ 1 byte đến tối đa 5 MB");

        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" when IsJpeg(header) => ".jpg",
            ".png" when IsPng(header) => ".png",
            ".webp" when IsWebp(header) => ".webp",
            ".jpg" or ".jpeg" or ".png" or ".webp"
                => throw new DomainException("image.invalid_type", "Nội dung tệp không phải ảnh JPG/PNG/WebP hợp lệ"),
            _ => throw new DomainException("image.invalid_type", "Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WebP"),
        };
    }

    private static bool IsJpeg(ReadOnlySpan<byte> h)
        => h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF;

    private static bool IsPng(ReadOnlySpan<byte> h)
        => h.Length >= 8
        && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47
        && h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A;

    private static bool IsWebp(ReadOnlySpan<byte> h)
        => h.Length >= 12
        && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
        && h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50;
}
