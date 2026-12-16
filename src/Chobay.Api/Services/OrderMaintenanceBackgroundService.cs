using Chobay.Api.Services;

namespace Chobay.Api.Services;

/// <summary>
/// Background service định kỳ gọi BLL tự huỷ đơn quá hạn thanh toán 15 phút (BR-ORD-02)
/// và tự hoàn tất đơn đã giao sau 7 ngày (BR-ORD-03).
/// </summary>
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
                var svc = scope.ServiceProvider.GetRequiredService<IOrderMaintenanceService>();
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
