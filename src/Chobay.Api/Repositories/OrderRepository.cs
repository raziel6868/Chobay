using Chobay.Api.Data;
using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chobay.Api.Repositories;

public class OrderRepository(ChobayDbContext db) : IOrderRepository
{
    public Task<Order?> FindByIdAsync(int id)
        => db.Orders.FindAsync(id).AsTask();

    public Task<Order?> FindByIdWithItemsAsync(int id, bool asNoTracking = false)
    {
        var query = asNoTracking ? db.Orders.AsNoTracking() : db.Orders.AsQueryable();
        return query.Include(o => o.Items).SingleOrDefaultAsync(o => o.Id == id);
    }

    public Task<Order?> FindByIdAndBuyerAsync(int id, int buyerId)
        => db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.BuyerId == buyerId);

    public Task<Order?> FindByIdAndSellerAsync(int id, int sellerId)
        => db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.SellerId == sellerId);

    public Task<List<Order>> GetByBuyerWithItemsAsync(int buyerId)
        => db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.BuyerId == buyerId)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

    public Task<List<Order>> GetBySellerWithItemsAsync(int sellerId, OrderStatus? status)
    {
        var query = db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.SellerId == sellerId);

        if (status is not null)
            query = query.Where(o => o.Status == status.Value);

        return query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();
    }

    public Task<List<Order>> GetAllWithItemsAsync()
        => db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

    public Task<List<Order>> GetExpiredPendingWithItemsAsync(DateTime cutoffUtc, CancellationToken ct = default)
        => db.Orders
            .Include(o => o.Items)
            .Where(o => o.Status == OrderStatus.PendingPayment && o.CreatedAtUtc <= cutoffUtc)
            .ToListAsync(ct);

    public Task<List<Order>> GetDeliveredBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default)
        => db.Orders
            .Where(o => o.Status == OrderStatus.Delivered && o.DeliveredAtUtc != null && o.DeliveredAtUtc <= cutoffUtc)
            .ToListAsync(ct);

    public Task<List<Order>> GetSellerRevenueOrdersAsync(int sellerId, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.SellerId == sellerId
                     && o.Status != OrderStatus.PendingPayment
                     && o.Status != OrderStatus.Cancelled);

        if (fromUtc is not null)
        {
            var start = DateTime.SpecifyKind(fromUtc.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAtUtc >= start);
        }
        if (toUtc is not null)
        {
            var end = DateTime.SpecifyKind(toUtc.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAtUtc <= end);
        }

        return query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();
    }

    public Task<int> CountAllAsync()
        => db.Orders.CountAsync();

    public async Task<decimal> SumPaidRevenueAsync()
        => await db.Orders
            .Where(o => o.Status != OrderStatus.PendingPayment && o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total) ?? 0m;

    public Task<Dictionary<OrderStatus, int>> GetStatusCountsAsync()
        => db.Orders
            .GroupBy(o => o.Status)
            .ToDictionaryAsync(g => g.Key, g => g.Count());

    public Task AddRangeAsync(IEnumerable<Order> orders)
    {
        db.Orders.AddRange(orders);
        return Task.CompletedTask;
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = default)
        => db.Database.BeginTransactionAsync(ct);

    public async Task<bool> TryCancelPendingAtomicAsync(int orderId, string reason, DateTime cancelledAtUtc, CancellationToken ct = default)
    {
        var affected = await db.Orders
            .Where(o => o.Id == orderId && o.Status == OrderStatus.PendingPayment)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Cancelled)
                .SetProperty(o => o.CancelReason, reason)
                .SetProperty(o => o.CancelledAtUtc, cancelledAtUtc), ct);
        return affected > 0;
    }

    public async Task<bool> TryCancelFromStatusAtomicAsync(int orderId, OrderStatus expectedStatus, string reason, DateTime cancelledAtUtc, CancellationToken ct = default)
    {
        var affected = await db.Orders
            .Where(o => o.Id == orderId && o.Status == expectedStatus)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Cancelled)
                .SetProperty(o => o.CancelReason, reason)
                .SetProperty(o => o.CancelledAtUtc, cancelledAtUtc), ct);
        return affected > 0;
    }

    public async Task<bool> TryMarkPaidAtomicAsync(int orderId, DateTime paidAtUtc, CancellationToken ct = default)
    {
        var affected = await db.Orders
            .Where(o => o.Id == orderId && o.Status == OrderStatus.PendingPayment)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Paid)
                .SetProperty(o => o.PaidAtUtc, paidAtUtc), ct);
        return affected > 0;
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
        => db.SaveChangesAsync(ct);
}
