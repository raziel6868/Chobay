using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Orders;

public class IndexModel(ChobayApiClient api) : PageModel
{
    public List<OrderSummaryDto> Orders { get; set; } = [];
    public string? Error { get; set; }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostPayAsync(int orderId, string method, string idempotencyKey)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString("N") : idempotencyKey;
        var res = await api.PayOrderAsync(orderId, string.IsNullOrWhiteSpace(method) ? "ChobayPay" : method, key);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Thanh toán đơn #{orderId} thành công (Mã giao dịch: {res.Data?.ProviderTxnId}).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCancelAsync(int orderId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            Error = "Vui lòng nhập lý do huỷ đơn.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CancelOrderAsync(orderId, reason.Trim());
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã huỷ đơn #{orderId}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostConfirmDeliveryAsync(int orderId)
    {
        var res = await api.ConfirmDeliveryAsync(orderId);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã xác nhận nhận hàng đơn #{orderId}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCompleteAsync(int orderId)
    {
        var res = await api.CompleteOrderAsync(orderId);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đơn #{orderId} đã hoàn tất.";
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        var res = await api.GetMyOrdersAsync();
        if (res.Ok && res.Data is not null)
            Orders = res.Data;
        else
            Error ??= res.Error;
    }

    public static string StatusLabel(string status) => status switch
    {
        "PendingPayment" => "Chờ thanh toán",
        "Paid" => "Đã thanh toán",
        "Shipped" => "Đang vận chuyển",
        "Delivered" => "Đã giao hàng",
        "Completed" => "Hoàn tất",
        "Cancelled" => "Đã huỷ",
        _ => status,
    };

    public static string StatusIcon(string status) => status switch
    {
        "PendingPayment" => "bi-clock-history",
        "Paid" => "bi-credit-card-check",
        "Shipped" => "bi-truck",
        "Delivered" => "bi-box2-check",
        "Completed" => "bi-patch-check-fill",
        "Cancelled" => "bi-x-circle",
        _ => "bi-receipt",
    };

    public static string StatusBadge(string status) => status switch
    {
        "PendingPayment" => "bg-warning-subtle text-warning-emphasis border border-warning-subtle",
        "Paid" => "bg-info-subtle text-info-emphasis border border-info-subtle",
        "Shipped" => "bg-primary-subtle text-primary border border-primary-subtle",
        "Delivered" => "bg-success-subtle text-success border border-success-subtle",
        "Completed" => "bg-dark text-white",
        "Cancelled" => "bg-secondary-subtle text-secondary border border-secondary-subtle",
        _ => "bg-light text-dark border",
    };
}
