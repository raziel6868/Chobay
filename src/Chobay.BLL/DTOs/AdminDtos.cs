using Chobay.Domain.Listings;
using Chobay.Domain.Orders;

namespace Chobay.BLL.DTOs;

public record OrderStatusCountDto(OrderStatus Status, int Count);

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
    ListingStatus Status,
    int Quantity,
    int RawStock,
    bool IsActive,
    decimal? CurrentPrice,
    DateTime CreatedAtUtc);
