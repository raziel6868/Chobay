using Chobay.Api.DTOs;
using Chobay.Api.Infrastructure;
using Chobay.Api.Repositories;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;

namespace Chobay.Api.Services;

public record UploadedImageInput(string FileName, byte[] Content);

public interface IListingService
{
    Task<int> CreateDraftAsync(int sellerId, CreateListingRequest req);
    Task<bool> PublishAsync(int id, int sellerId);
    Task<bool> PauseAsync(int id, int sellerId);
    Task<bool> ResumeAsync(int id, int sellerId);
    Task<bool> EndAsync(int id, int sellerId);
    Task<bool> ChangePriceAsync(int id, int sellerId, ChangePriceRequest req);
    Task<bool> CancelScheduledPriceAsync(int id, int sellerId, DateTime effectiveFromUtc);
    Task<List<ListingImageDto>?> UploadImagesAsync(int id, int sellerId, IReadOnlyList<UploadedImageInput> files, CancellationToken ct = default);
    Task<bool> DeleteImageAsync(int id, int sellerId, int imageId);
    Task<ListingDetailDto?> GetDetailAsync(int id, int? callerId, bool canModerate = false);
    Task<List<SellerListingDto>> GetSellerListingsAsync(int sellerId);
    IQueryable<ListingODataDto> QueryCatalogOData();
}

public class ListingService(
    IListingRepository listings,
    IUserRepository users,
    ICategoryRepository categories,
    IListingImageStorage imageStorage,
    TimeProvider clock) : IListingService
{
    public async Task<int> CreateDraftAsync(int sellerId, CreateListingRequest req)
    {
        var user = await users.FindByIdAsync(sellerId);
        if (user is null)
            throw new DomainException("auth.invalid_credentials", "Tài khoản không tồn tại");

        if (!await categories.ExistsAsync(req.CategoryId))
            throw new DomainException("listing.invalid_category", "Danh mục không tồn tại");

        var now = clock.GetUtcNow().UtcDateTime;
        var listing = Listing.CreateDraft(
            user.Id,
            user.IsSellerVerified,
            req.CategoryId,
            req.Title,
            req.Description ?? "",
            req.Condition,
            req.Price,
            req.Quantity,
            req.ShippingFee,
            now);

        await listings.AddAsync(listing);
        await listings.SaveChangesAsync();
        return listing.Id;
    }

    public async Task<bool> PublishAsync(int id, int sellerId)
    {
        var listing = await listings.FindOwnedAsync(id, sellerId);
        if (listing is null) return false;

        listing.Publish();
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<bool> PauseAsync(int id, int sellerId)
    {
        var listing = await listings.FindOwnedAsync(id, sellerId);
        if (listing is null) return false;

        listing.Pause();
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ResumeAsync(int id, int sellerId)
    {
        var listing = await listings.FindOwnedAsync(id, sellerId);
        if (listing is null) return false;

        listing.Resume();
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<bool> EndAsync(int id, int sellerId)
    {
        var listing = await listings.FindOwnedAsync(id, sellerId);
        if (listing is null) return false;

        listing.End();
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ChangePriceAsync(int id, int sellerId, ChangePriceRequest req)
    {
        var listing = await listings.FindOwnedWithPricesAsync(id, sellerId);
        if (listing is null) return false;

        var now = clock.GetUtcNow().UtcDateTime;
        var effectiveUtc = req.EffectiveFromUtc is null
            ? now
            : req.EffectiveFromUtc.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(req.EffectiveFromUtc.Value, DateTimeKind.Utc)
                : req.EffectiveFromUtc.Value.ToUniversalTime();

        listing.ChangePrice(req.Price, effectiveUtc, now);
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<bool> CancelScheduledPriceAsync(int id, int sellerId, DateTime effectiveFromUtc)
    {
        var listing = await listings.FindOwnedWithPricesAsync(id, sellerId);
        if (listing is null) return false;

        var targetUtc = effectiveFromUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(effectiveFromUtc, DateTimeKind.Utc)
            : effectiveFromUtc.ToUniversalTime();

        listing.CancelScheduledPrice(targetUtc, clock.GetUtcNow().UtcDateTime);
        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<List<ListingImageDto>?> UploadImagesAsync(
        int id,
        int sellerId,
        IReadOnlyList<UploadedImageInput> files,
        CancellationToken ct = default)
    {
        var listing = await listings.FindOwnedWithImagesAsync(id, sellerId);
        if (listing is null) return null;

        if (listing.Status == ListingStatus.Ended)
            throw new DomainException("listing.invalid_transition", "Không thể tải ảnh cho tin đã kết thúc");

        if (files.Count == 0)
            throw new DomainException("image.required", "Vui lòng chọn ít nhất 1 tệp ảnh");

        if (listing.Images.Count + files.Count > ListingImageRules.MaxImagesPerListing)
            throw new DomainException("listing.too_many_images", $"Mỗi tin đăng chỉ được lưu tối đa {ListingImageRules.MaxImagesPerListing} ảnh");

        // Kiểm tra toàn bộ định dạng & magic bytes trước khi lưu bất kỳ tệp nào xuống đĩa.
        var normalizedExts = new string[files.Count];
        for (var i = 0; i < files.Count; i++)
        {
            normalizedExts[i] = ListingImageRules.ValidateAndNormalizeExtension(
                files[i].FileName,
                files[i].Content,
                files[i].Content.Length);
        }

        var nextOrder = listing.Images.Count == 0 ? 0 : listing.Images.Max(i => i.SortOrder) + 1;
        var savedUrls = new List<string>(files.Count);
        try
        {
            for (var i = 0; i < files.Count; i++)
            {
                var url = await imageStorage.SaveAsync(files[i].Content, normalizedExts[i], ct);
                savedUrls.Add(url);
                listing.Images.Add(new ListingImage
                {
                    ListingId = listing.Id,
                    Url = url,
                    SortOrder = nextOrder + i,
                });
            }

            await listings.SaveChangesAsync();
        }
        catch
        {
            foreach (var url in savedUrls)
                imageStorage.DeleteIfUploaded(url);
            throw;
        }

        return listing.Images
            .OrderBy(i => i.SortOrder)
            .Select(i => new ListingImageDto(i.Id, i.Url, i.SortOrder))
            .ToList();
    }

    public async Task<bool> DeleteImageAsync(int id, int sellerId, int imageId)
    {
        var listing = await listings.FindOwnedWithImagesAsync(id, sellerId);
        if (listing is null) return false;

        var removed = listing.RemoveImage(imageId);
        await listings.SaveChangesAsync();
        imageStorage.DeleteIfUploaded(removed.Url);
        return true;
    }

    public async Task<ListingDetailDto?> GetDetailAsync(int id, int? callerId, bool canModerate = false)
    {
        var listing = await listings.FindByIdWithDetailsAsync(id);
        if (listing is null) return null;

        if (listing.Status != ListingStatus.Published && callerId != listing.SellerId && !canModerate)
            return null;

        var names = await users.GetDisplayNamesAsync([listing.SellerId]);
        var sellerName = names.GetValueOrDefault(listing.SellerId, "");
        var categoryName = await categories.GetNameByIdAsync(listing.CategoryId) ?? "";

        var now = clock.GetUtcNow().UtcDateTime;
        var isOwnerOrMod = callerId == listing.SellerId || canModerate;
        var visiblePrices = (isOwnerOrMod
                ? listing.Prices
                : listing.Prices.Where(p => p.EffectiveFromUtc <= now))
            .OrderByDescending(p => p.EffectiveFromUtc)
            .Select(p => new ListingPriceDto(p.Price, p.EffectiveFromUtc))
            .ToList();

        return new ListingDetailDto(
            listing.Id,
            listing.Title,
            listing.Description,
            listing.Condition,
            listing.Status,
            listing.SellerId,
            sellerName,
            listing.CategoryId,
            categoryName,
            PriceSchedule.CurrentPrice(listing.Prices, now),
            PriceSchedule.PreviousPrice(listing.Prices, now),
            listing.Stock.Quantity,
            listing.Stock.IsActive,
            listing.IsPurchasable,
            listing.ShippingFee,
            listing.Images.OrderBy(i => i.SortOrder).Select(i => new ListingImageDto(i.Id, i.Url, i.SortOrder)).ToList(),
            visiblePrices,
            PriceSchedule.DiscountReferencePrice(listing.Prices, now));
    }

    public async Task<List<SellerListingDto>> GetSellerListingsAsync(int sellerId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var categoryMap = await categories.GetNameMapAsync();
        var items = await listings.GetBySellerWithDetailsAsync(sellerId);

        return items.Select(l =>
        {
            var imgs = l.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new ListingImageDto(i.Id, i.Url, i.SortOrder))
                .ToList();

            return new SellerListingDto(
                l.Id,
                l.Title,
                l.CategoryId,
                categoryMap.GetValueOrDefault(l.CategoryId, ""),
                l.Condition,
                l.Status,
                PriceSchedule.CurrentPrice(l.Prices, now),
                PriceSchedule.PreviousPrice(l.Prices, now),
                l.Stock.Quantity,
                l.Stock.Raw,
                l.Stock.IsActive,
                l.IsPurchasable,
                l.ShippingFee,
                l.CreatedAtUtc,
                imgs.Select(i => i.Url).FirstOrDefault(),
                l.Prices.OrderByDescending(p => p.EffectiveFromUtc).Select(p => new ListingPriceDto(p.Price, p.EffectiveFromUtc)).ToList(),
                imgs,
                PriceSchedule.DiscountReferencePrice(l.Prices, now));
        }).ToList();
    }

    public IQueryable<ListingODataDto> QueryCatalogOData()
        => listings.QueryCatalogOData(clock.GetUtcNow().UtcDateTime);
}
