using System.Text.RegularExpressions;

namespace Chobay.Api.Infrastructure;

public interface IListingImageStorage
{
    Task<string> SaveAsync(byte[] bytes, string normalizedExtension, CancellationToken ct = default);
    bool TryResolveFile(string fileName, out string physicalPath, out string contentType);
    void DeleteIfUploaded(string url);
}

/// <summary>
/// Lưu ảnh sản phẩm người bán tải lên ở thư mục cục bộ ngoài wwwroot (theo chuẩn OWASP: đặt tên GUID ngẫu nhiên,
/// whitelist regex tên tệp và chỉ phục vụ qua controller với header X-Content-Type-Options: nosniff).
/// </summary>
public sealed partial class LocalListingImageStorage : IListingImageStorage
{
    public const string PublicUrlPrefix = "/uploads/listings/";

    private readonly string _rootDirectory;

    [GeneratedRegex("^[a-f0-9]{32}\\.(jpg|png|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeFileNameRegex();

    public LocalListingImageStorage(IWebHostEnvironment env, IConfiguration config)
    {
        var configured = config["Storage:ListingImagesPath"];
        var relativeOrAbs = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine("Uploads", "listings")
            : configured;
        var full = Path.IsPathRooted(relativeOrAbs)
            ? relativeOrAbs
            : Path.Combine(env.ContentRootPath, relativeOrAbs);

        _rootDirectory = Path.GetFullPath(full);
        Directory.CreateDirectory(_rootDirectory);
    }

    public async Task<string> SaveAsync(byte[] bytes, string normalizedExtension, CancellationToken ct = default)
    {
        var fileName = $"{Guid.NewGuid():N}{normalizedExtension.ToLowerInvariant()}";
        var fullPath = Path.GetFullPath(Path.Combine(_rootDirectory, fileName));
        if (!fullPath.StartsWith(_rootDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Đường dẫn lưu tệp không hợp lệ.");

        await File.WriteAllBytesAsync(fullPath, bytes, ct);
        return PublicUrlPrefix + fileName;
    }

    public bool TryResolveFile(string fileName, out string physicalPath, out string contentType)
    {
        physicalPath = "";
        contentType = "";

        if (string.IsNullOrWhiteSpace(fileName) || !SafeFileNameRegex().IsMatch(fileName))
            return false;

        var fullPath = Path.GetFullPath(Path.Combine(_rootDirectory, fileName));
        if (!fullPath.StartsWith(_rootDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(fullPath))
        {
            return false;
        }

        contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream",
        };
        physicalPath = fullPath;
        return true;
    }

    public void DeleteIfUploaded(string url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !url.StartsWith(PublicUrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fileName = url[PublicUrlPrefix.Length..];
        if (!SafeFileNameRegex().IsMatch(fileName))
            return;

        var fullPath = Path.GetFullPath(Path.Combine(_rootDirectory, fileName));
        if (fullPath.StartsWith(_rootDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
