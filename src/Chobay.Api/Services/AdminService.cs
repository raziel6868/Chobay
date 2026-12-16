using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;

namespace Chobay.Api.Services;

public interface IAdminService
{
    Task<AdminDashboardDto> GetDashboardAsync();
    Task<List<AdminUserDto>> GetUsersAsync();
    Task<bool> LockUserAsync(int id, int callerId, AdminPermission callerPermissions);
    Task<bool> UnlockUserAsync(int id, AdminPermission callerPermissions);
    Task<List<AdminListingDto>> GetListingsAsync();
    Task<bool> HideListingAsync(int id);
    Task<List<OrderSummaryDto>> GetAllOrdersAsync();
}

public class AdminService(
    IUserRepository users,
    IListingRepository listings,
    IOrderRepository orders,
    ICategoryRepository categories,
    TimeProvider clock) : IAdminService
{
    public async Task<AdminDashboardDto> GetDashboardAsync()
    {
        var totalUsers = await users.CountAsync();
        var lockedUsers = await users.CountLockedAsync();
        var activeListings = await listings.CountActiveAsync();
        var totalListings = await listings.CountAllAsync();
        var totalOrders = await orders.CountAllAsync();
        var paidRevenue = await orders.SumPaidRevenueAsync();
        var statusCounts = await orders.GetStatusCountsAsync();

        var byStatus = statusCounts
            .Select(kv => new OrderStatusCountDto(kv.Key, kv.Value))
            .ToList();

        return new AdminDashboardDto(
            totalUsers,
            lockedUsers,
            activeListings,
            totalListings - activeListings,
            totalOrders,
            paidRevenue,
            byStatus);
    }

    public async Task<List<AdminUserDto>> GetUsersAsync()
    {
        var list = await users.GetAllAsync();
        return list.Select(u => new AdminUserDto(
            u.Id,
            u.Email,
            u.DisplayName,
            u.IsSellerVerified,
            (int)u.AdminPermissions,
            u.IsLocked,
            u.CreatedAtUtc)).ToList();
    }

    public async Task<bool> LockUserAsync(int id, int callerId, AdminPermission callerPermissions)
    {
        if (id == callerId)
            throw new DomainException("admin.cannot_lock_self", "Không thể tự khoá tài khoản quản trị của chính mình");

        var user = await users.FindByIdAsync(id);
        if (user is null) return false;

        if (user.AdminPermissions != AdminPermission.None && !Permissions.HasAll(callerPermissions, AdminPermission.ManageAdmins))
            throw new DomainException("admin.manage_admins.forbidden", "Chỉ quản trị toàn quyền mới được thao tác trên tài khoản quản trị khác");

        // Khoá tài khoản và tạm ngừng toàn bộ tin đang bán của seller trong cùng một transaction.
        await using var tx = await orders.BeginTransactionAsync();
        user.IsLocked = true;
        await users.SaveChangesAsync();
        await listings.PauseAllActiveBySellerAtomicAsync(user.Id);
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> UnlockUserAsync(int id, AdminPermission callerPermissions)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return false;

        if (user.AdminPermissions != AdminPermission.None && !Permissions.HasAll(callerPermissions, AdminPermission.ManageAdmins))
            throw new DomainException("admin.manage_admins.forbidden", "Chỉ quản trị toàn quyền mới được thao tác trên tài khoản quản trị khác");

        // Chỉ mở khoá tài khoản; không tự động mở bán lại các tin đã tạm ngừng.
        user.IsLocked = false;
        await users.SaveChangesAsync();
        return true;
    }

    public async Task<List<AdminListingDto>> GetListingsAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var allListings = await listings.GetAllWithPricesAsync();
        var sellers = await users.GetDisplayNamesAsync(allListings.Select(l => l.SellerId));
        var categoryMap = await categories.GetNameMapAsync();

        return allListings.Select(l => new AdminListingDto(
            l.Id,
            l.Title,
            l.SellerId,
            sellers.GetValueOrDefault(l.SellerId, $"Seller #{l.SellerId}"),
            categoryMap.GetValueOrDefault(l.CategoryId, ""),
            l.Status,
            l.Stock.Quantity,
            l.Stock.Raw,
            l.Stock.IsActive,
            PriceSchedule.CurrentPrice(l.Prices, now),
            l.CreatedAtUtc)).ToList();
    }

    public async Task<bool> HideListingAsync(int id)
    {
        var listing = await listings.FindByIdAsync(id);
        if (listing is null) return false;

        // Ẩn / gỡ tin vi phạm vĩnh viễn: đưa về Ended (đồng thời lật bit âm) để người bán không thể mở bán lại.
        if (listing.Status != ListingStatus.Ended)
            listing.End();
        else
            listing.Stock = listing.Stock.Pause();

        await listings.SaveChangesAsync();
        return true;
    }

    public async Task<List<OrderSummaryDto>> GetAllOrdersAsync()
    {
        var allOrders = await orders.GetAllWithItemsAsync();
        return await OrderService.MapSummariesAsync(allOrders, users);
    }
}
