using System.ComponentModel.DataAnnotations;
using Chobay.Domain.Listings;

namespace Chobay.Api.DTOs;

public record CategoryDto(int Id, string Name);

public record CreateListingRequest(
    int CategoryId,
    [Required] string Title,
    string? Description,
    ItemCondition Condition,
    decimal Price,
    int Quantity,
    decimal ShippingFee);

public record ChangePriceRequest(decimal Price, DateTime? EffectiveFromUtc = null);

public record ListingPriceDto(decimal Price, DateTime EffectiveFromUtc);

public record ListingImageDto(int Id, string Url, int SortOrder);

public record ListingDetailDto(
    int Id,
    string Title,
    string Description,
    ItemCondition Condition,
    ListingStatus Status,
    int SellerId,
    string SellerName,
    int CategoryId,
    string CategoryName,
    decimal? CurrentPrice,
    decimal? PreviousPrice,
    int Quantity,
    bool IsActive,
    bool IsPurchasable,
    decimal ShippingFee,
    List<ListingImageDto> Images,
    List<ListingPriceDto> Prices,
    decimal? DiscountReferencePrice = null);

public record SellerListingDto(
    int Id,
    string Title,
    int CategoryId,
    string CategoryName,
    ItemCondition Condition,
    ListingStatus Status,
    decimal? CurrentPrice,
    decimal? PreviousPrice,
    int Quantity,
    int RawStock,
    bool IsActive,
    bool IsPurchasable,
    decimal ShippingFee,
    DateTime CreatedAtUtc,
    string? ThumbnailUrl,
    List<ListingPriceDto> PriceHistory,
    List<ListingImageDto> Images,
    decimal? DiscountReferencePrice = null);
