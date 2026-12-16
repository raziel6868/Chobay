using System.ComponentModel.DataAnnotations;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;

namespace Chobay.Api.DTOs;

public record AddressDto(
    int Id,
    string FullName,
    string Phone,
    string Line,
    string City,
    bool IsDefault,
    string Snapshot);

public record CreateAddressRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, MaxLength(20)] string Phone,
    [Required, MaxLength(200)] string Line,
    [Required, MaxLength(100)] string City,
    bool IsDefault = false);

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

public record CartDto(
    List<CartSellerGroupDto> Groups,
    int TotalItems,
    decimal GrandTotal);

public record AddToCartRequest(int ListingId, int Quantity);

public record UpdateCartItemRequest(int Quantity);

public record CheckoutRequest(int AddressId, List<int>? ListingIds = null, decimal? ExpectedTotal = null);

public record CheckoutOrderDto(int OrderId, int SellerId, decimal Total);

public record OrderItemDto(
    int ListingId,
    string TitleSnapshot,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal);

public record OrderSummaryDto(
    int Id,
    int BuyerId,
    string BuyerName,
    int SellerId,
    string SellerName,
    OrderStatus Status,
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
    FeedbackDirection Direction,
    FeedbackRating Rating,
    string Comment,
    DateTime CreatedAtUtc);

public record PaymentDto(
    int PaymentId,
    string ProviderTxnId,
    PaymentMethod Method,
    decimal Amount,
    DateTime CreatedAtUtc);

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
    OrderStatus Status,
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

public record PayRequest(PaymentMethod Method);

public record ConfirmBankTransferRequest([Required, MaxLength(80)] string BankTransactionId, decimal ReceivedAmount);

public record PayResponse(int PaymentId, string ProviderTxnId);

public record CancelOrderRequest([Required] string Reason);

public record ShipOrderRequest([Required] string Carrier, [Required] string TrackingNumber);

public record LeaveFeedbackRequest(FeedbackRating Rating, [MaxLength(500)] string? Comment);

public record SalesReportRow(
    int OrderId,
    DateTime CreatedAtUtc,
    OrderStatus Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    int ItemCount);
