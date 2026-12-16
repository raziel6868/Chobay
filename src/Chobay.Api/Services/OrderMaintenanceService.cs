using Chobay.Api.Data;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Services;

/// <summary>
/// Tự động huỷ đơn quá hạn thanh toán 15 phút (BR-ORD-02) và tự động hoàn tất đơn đã giao sau 7 ngày (BR-ORD-03).
/// </summary>
public class OrderMaintenanceService(ChobayDbContext db, TimeProvider clock)
{
    public async Task<int> CancelExpiredOrdersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - PaymentExpiryPolicy.DefaultWindow;

        var candidates = await db.Orders
            .Include(o => o.Items)
            .Where(o => o.Status == OrderStatus.PendingPayment && o.CreatedAtUtc <= cutoff)
            .ToListAsync(ct);

        var count = 0;
        foreach (var order in candidates)
        {
            if (!PaymentExpiryPolicy.IsExpired(order, now, PaymentExpiryPolicy.DefaultWindow))
                continue;

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            order.Cancel(Actor.System, "Quá hạn thanh toán 15 phút", now);

            foreach (var item in order.Items)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Listings
                    SET Stock = CASE WHEN Stock >= 0 THEN Stock + {item.Quantity} ELSE Stock - {item.Quantity} END
                    WHERE Id = {item.ListingId}", ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            count++;
        }

        return count;
    }

    public async Task<int> AutoCompleteOrdersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - AutoCompletePolicy.DefaultReturnWindow;

        var candidates = await db.Orders
            .Where(o => o.Status == OrderStatus.Delivered && o.DeliveredAtUtc != null && o.DeliveredAtUtc <= cutoff)
            .ToListAsync(ct);

        var count = 0;
        foreach (var order in candidates)
        {
            if (!AutoCompletePolicy.ShouldAutoComplete(order, now, AutoCompletePolicy.DefaultReturnWindow))
                continue;

            order.Complete(Actor.System, now);
            count++;
        }

        if (count > 0)
            await db.SaveChangesAsync(ct);

        return count;
    }
}

public class OrderMaintenanceBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<OrderMaintenanceBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<OrderMaintenanceService>();
                var cancelled = await svc.CancelExpiredOrdersAsync(stoppingToken);
                var completed = await svc.AutoCompleteOrdersAsync(stoppingToken);
                if (cancelled > 0 || completed > 0)
                    logger.LogInformation("Bảo trì đơn hàng: tự huỷ {Cancelled}, tự hoàn tất {Completed}", cancelled, completed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi chạy bảo trì đơn hàng định kỳ");
            }
        }
    }
}
