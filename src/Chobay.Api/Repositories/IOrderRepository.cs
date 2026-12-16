using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chobay.Api.Repositories;

public interface IOrderRepository
{
    Task<Order?> FindByIdAsync(int id);
    Task<Order?> FindByIdWithItemsAsync(int id, bool asNoTracking = false);
    Task<Order?> FindByIdAndBuyerAsync(int id, int buyerId);
    Task<Order?> FindByIdAndSellerAsync(int id, int sellerId);
    Task<List<Order>> GetByBuyerWithItemsAsync(int buyerId);
    Task<List<Order>> GetBySellerWithItemsAsync(int sellerId, OrderStatus? status);
    Task<List<Order>> GetAllWithItemsAsync();
    Task<List<Order>> GetExpiredPendingWithItemsAsync(DateTime cutoffUtc, CancellationToken ct = default);
    Task<List<Order>> GetDeliveredBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default);
    Task<List<Order>> GetSellerRevenueOrdersAsync(int sellerId, DateTime? fromUtc, DateTime? toUtc);
    Task<int> CountAllAsync();
    Task<decimal> SumPaidRevenueAsync();
    Task<Dictionary<OrderStatus, int>> GetStatusCountsAsync();
    Task AddRangeAsync(IEnumerable<Order> orders);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = default);
    Task<bool> TryCancelPendingAtomicAsync(int orderId, string reason, DateTime cancelledAtUtc, CancellationToken ct = default);
    Task<bool> TryCancelFromStatusAtomicAsync(int orderId, OrderStatus expectedStatus, string reason, DateTime cancelledAtUtc, CancellationToken ct = default);
    Task<bool> TryMarkPaidAtomicAsync(int orderId, DateTime paidAtUtc, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
