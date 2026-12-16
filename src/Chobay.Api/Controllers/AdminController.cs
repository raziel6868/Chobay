using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Admin;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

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

[ApiController]
[Route("api/admin")]
public class AdminController(ChobayDbContext db, TimeProvider clock) : ControllerBase
{
    [HasPermission(AdminPermission.ViewDashboard)]
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard()
    {
        var totalUsers = await db.Users.CountAsync();
        var lockedUsers = await db.Users.CountAsync(u => u.IsLocked);

        // Stock >= 0 nghĩa là đang bán (lật bit).
        var activeListings = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM Listings WHERE Status = {(int)ListingStatus.Published} AND Stock >= 0")
            .SingleAsync();
        var totalListings = await db.Listings.CountAsync();

        var totalOrders = await db.Orders.CountAsync();
        var paidRevenue = await db.Orders
            .Where(o => o.Status != OrderStatus.PendingPayment && o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total) ?? 0m;

        var byStatus = await db.Orders
            .GroupBy(o => o.Status)
            .Select(g => new OrderStatusCountDto(g.Key, g.Count()))
            .ToListAsync();

        return new AdminDashboardDto(
            totalUsers,
            lockedUsers,
            activeListings,
            totalListings - activeListings,
            totalOrders,
            paidRevenue,
            byStatus);
    }

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpGet("users")]
    public async Task<ActionResult<List<AdminUserDto>>> GetUsers()
        => await db.Users
            .AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => new AdminUserDto(
                u.Id,
                u.Email,
                u.DisplayName,
                u.IsSellerVerified,
                (int)u.AdminPermissions,
                u.IsLocked,
                u.CreatedAtUtc))
            .ToListAsync();

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpPost("users/{id:int}/lock")]
    public async Task<IActionResult> LockUser(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsLocked = true;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpPost("users/{id:int}/unlock")]
    public async Task<IActionResult> UnlockUser(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsLocked = false;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HasPermission(AdminPermission.ModerateListings)]
    [HttpGet("listings")]
    public async Task<ActionResult<List<AdminListingDto>>> GetListings()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var sellers = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

        var listings = await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        return listings.Select(l => new AdminListingDto(
            l.Id,
            l.Title,
            l.SellerId,
            sellers.GetValueOrDefault(l.SellerId, $"Seller #{l.SellerId}"),
            categories.GetValueOrDefault(l.CategoryId, ""),
            l.Status,
            l.Stock.Quantity,
            l.Stock.Raw,
            l.Stock.IsActive,
            PriceSchedule.CurrentPrice(l.Prices, now),
            l.CreatedAtUtc)).ToList();
    }

    [HasPermission(AdminPermission.ModerateListings)]
    [HttpPost("listings/{id:int}/hide")]
    public async Task<IActionResult> HideListing(int id)
    {
        var listing = await db.Listings.FindAsync(id);
        if (listing is null) return NotFound();

        // Ẩn tin vi phạm bằng cách chuyển tồn kho sang trạng thái tạm ngừng (lật bit âm).
        listing.Stock = listing.Stock.Pause();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HasPermission(AdminPermission.ViewAllOrders)]
    [HttpGet("orders")]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetAllOrders()
    {
        var orders = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

        var userIds = orders.SelectMany(o => new[] { o.BuyerId, o.SellerId }).Distinct().ToList();
        var names = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        return orders.Select(o => new OrderSummaryDto(
            o.Id,
            o.BuyerId,
            names.GetValueOrDefault(o.BuyerId, $"User #{o.BuyerId}"),
            o.SellerId,
            names.GetValueOrDefault(o.SellerId, $"Seller #{o.SellerId}"),
            o.Status,
            o.Subtotal,
            o.ShippingFee,
            o.Total,
            o.Carrier,
            o.TrackingNumber,
            o.CreatedAtUtc,
            o.PaidAtUtc,
            o.ShippedAtUtc,
            o.DeliveredAtUtc,
            o.CompletedAtUtc,
            o.CancelledAtUtc,
            o.Items.Select(i => new OrderItemDto(i.ListingId, i.TitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal)).ToList()
        )).ToList();
    }
}
