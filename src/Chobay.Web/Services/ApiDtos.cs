using System.Text.Json.Serialization;

namespace Chobay.Web.Services;

// ---- OData ----
public class ODataResponse<T>
{
    [JsonPropertyName("@odata.count")]
    public int? Count { get; set; }

    [JsonPropertyName("value")]
    public List<T> Value { get; set; } = [];
}

public record ListingODataDto(
    int Id,
    int SellerId,
    string SellerName,
    int CategoryId,
    string CategoryName,
    string Title,
    string Condition,
    decimal ShippingFee,
    int Quantity,
    decimal CurrentPrice,
    decimal? PreviousPrice,
    string? ThumbnailUrl,
    DateTime CreatedAtUtc,
    decimal? DiscountReferencePrice = null);

// ---- Danh mục & Tin đăng ----
public record CategoryDto(int Id, string Name);
public record ListingImageDto(int Id, string Url, int SortOrder);
public record ListingPriceDto(decimal Price, DateTime EffectiveFromUtc);

public record ListingDetailDto(
    int Id,
    string Title,
    string Description,
    string Condition,
    string Status,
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
    string Condition,
    string Status,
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
    List<ListingImageDto>? Images = null,
    decimal? DiscountReferencePrice = null);

public record CreateListingResponse(int Id);

// ---- Giỏ hàng & Thanh toán ----
public record AddressDto(int Id, string FullName, string Phone, string Line, string City, bool IsDefault, string Snapshot);

public record CartLineDto(
    int ListingId,
    string Title,
    decimal UnitPrice,
    int Quantity,
    int AvailableStock,
    decimal ShippingFee,
    decimal LineTotal,
    string? ThumbnailUrl,
    bool IsPurchasable);

public record CartSellerGroupDto(
    int SellerId,
    string SellerName,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    List<CartLineDto> Items);

public record CartDto(List<CartSellerGroupDto> Groups, int TotalItems, decimal GrandTotal);

public record CheckoutOrderDto(int OrderId, int SellerId, decimal Total);
public record PayResponse(int PaymentId, string ProviderTxnId);

// ---- Đơn hàng & Đánh giá ----
public record OrderItemDto(int ListingId, string TitleSnapshot, decimal UnitPrice, int Quantity, decimal LineTotal);

public record OrderSummaryDto(
    int Id,
    int BuyerId,
    string BuyerName,
    int SellerId,
    string SellerName,
    string Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    string? Carrier,
    string? TrackingNumber,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    List<OrderItemDto> Items,
    bool HasLeftFeedback = false,
    string? CancelReason = null);

public record FeedbackDto(
    int Id,
    int FromUserId,
    int ToUserId,
    string Direction,
    string Rating,
    string Comment,
    DateTime CreatedAtUtc);

public record PaymentDto(int PaymentId, string ProviderTxnId, string Method, decimal Amount, DateTime CreatedAtUtc);

public record VietQrInfoDto(
    string BankCode,
    string BankName,
    string AccountNo,
    string AccountName,
    decimal Amount,
    string TransferContent,
    string QrImageUrl);

public record OrderDetailDto(
    int Id,
    int BuyerId,
    string BuyerName,
    int SellerId,
    string SellerName,
    string Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    string ShippingAddress,
    string? Carrier,
    string? TrackingNumber,
    string? CancelReason,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    List<OrderItemDto> Items,
    PaymentDto? Payment,
    List<FeedbackDto> Feedbacks,
    VietQrInfoDto? VietQr = null);

public record FeedbackSummaryDto(int Positive, int Neutral, int Negative, int Score, decimal? PositivePercent);

public record SalesReportRowDto(
    int OrderId,
    DateTime CreatedAtUtc,
    string Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    int ItemCount);

// ---- Quản trị ----
public record OrderStatusCountDto(string Status, int Count);

public record AdminDashboardDto(
    int TotalUsers,
    int LockedUsers,
    int ActiveListings,
    int PausedOrEndedListings,
    int TotalOrders,
    decimal PaidRevenue,
    List<OrderStatusCountDto> OrdersByStatus);

public record AdminUserDto(
    int Id,
    string Email,
    string DisplayName,
    bool IsSellerVerified,
    int AdminPermissions,
    bool IsLocked,
    DateTime CreatedAtUtc);

public record AdminListingDto(
    int Id,
    string Title,
    int SellerId,
    string SellerName,
    string CategoryName,
    string Status,
    int Quantity,
    int RawStock,
    bool IsActive,
    decimal? CurrentPrice,
    DateTime CreatedAtUtc);
