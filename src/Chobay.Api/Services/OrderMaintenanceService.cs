using Chobay.Api.Repositories;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;

namespace Chobay.Api.Services;

public interface IOrderMaintenanceService
{
    Task<int> CancelExpiredOrdersAsync(CancellationToken ct = default);
    Task<int> AutoCompleteOrdersAsync(CancellationToken ct = default);
}

/// <summary>
/// Tự động huỷ đơn quá hạn thanh toán 15 phút (BR-ORD-02) và tự động hoàn tất đơn đã giao sau 7 ngày (BR-ORD-03).
/// </summary>
public class OrderMaintenanceService(
    IOrderRepository orders,
    IListingRepository listings,
    TimeProvider clock) : IOrderMaintenanceService
{
    public async Task<int> CancelExpiredOrdersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - PaymentExpiryPolicy.DefaultWindow;

        var candidates = await orders.GetExpiredPendingWithItemsAsync(cutoff, ct);

        var count = 0;
        foreach (var order in candidates)
        {
            if (!PaymentExpiryPolicy.IsExpired(order, now, PaymentExpiryPolicy.DefaultWindow))
                continue;

            await using var tx = await orders.BeginTransactionAsync(ct);
            var cancelled = await orders.TryCancelPendingAtomicAsync(order.Id, "Quá hạn thanh toán 15 phút", now, ct);
            if (!cancelled)
            {
                await tx.RollbackAsync(ct);
                continue;
            }

            foreach (var item in order.Items)
            {
                await listings.RestockAtomicAsync(item.ListingId, item.Quantity, ct);
            }

            await tx.CommitAsync(ct);
            count++;
        }

        return count;
    }

    public async Task<int> AutoCompleteOrdersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - AutoCompletePolicy.DefaultReturnWindow;

        var candidates = await orders.GetDeliveredBeforeAsync(cutoff, ct);

        var count = 0;
        foreach (var order in candidates)
        {
            if (!AutoCompletePolicy.ShouldAutoComplete(order, now, AutoCompletePolicy.DefaultReturnWindow))
                continue;

            order.Complete(Actor.System, now);
            count++;
        }

        if (count > 0)
            await orders.SaveChangesAsync(ct);

        return count;
    }
}
