using System.Security.Claims;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Orders;

public class DetailModel(ChobayApiClient api) : PageModel
{
    public OrderDetailDto? Order { get; set; }
    public string? Error { get; set; }
    public int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public int PermissionMask => int.TryParse(User.FindFirstValue(WebClaims.Permissions), out var p) ? p : 0;
    public bool CanResolveDisputes => (PermissionMask & 16) == 16;

    [BindProperty] public string Rating { get; set; } = "Positive";
    [BindProperty] public string? Comment { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var res = await api.GetOrderAsync(id);
        if (!res.Ok || res.Data is null)
            return NotFound();

        Order = res.Data;
        return Page();
    }

    public async Task<IActionResult> OnPostLeaveFeedbackAsync(int id)
    {
        var res = await api.LeaveFeedbackAsync(id, Rating, Comment);
        if (!res.Ok)
        {
            Error = res.Error;
            return await OnGetAsync(id);
        }

        TempData["Flash"] = "Cảm ơn bạn đã gửi đánh giá!";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostPayAsync(int id, string method, string idempotencyKey)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString("N") : idempotencyKey;
        var res = await api.PayOrderAsync(id, string.IsNullOrWhiteSpace(method) ? "ChobayPay" : method, key);
        if (!res.Ok) { Error = res.Error; return await OnGetAsync(id); }
        TempData["Flash"] = $"Thanh toán đơn #{id} thành công (Mã giao dịch: {res.Data?.ProviderTxnId}).";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostCancelAsync(int id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            Error = "Vui lòng nhập lý do huỷ đơn.";
            return await OnGetAsync(id);
        }
        var res = await api.CancelOrderAsync(id, reason.Trim());
        if (!res.Ok) { Error = res.Error; return await OnGetAsync(id); }
        TempData["Flash"] = $"Đã huỷ đơn #{id} và hoàn lại tồn kho.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostConfirmDeliveryAsync(int id)
    {
        var res = await api.ConfirmDeliveryAsync(id);
        if (!res.Ok) { Error = res.Error; return await OnGetAsync(id); }
        TempData["Flash"] = $"Đã xác nhận nhận hàng đơn #{id}.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostCompleteAsync(int id)
    {
        var res = await api.CompleteOrderAsync(id);
        if (!res.Ok) { Error = res.Error; return await OnGetAsync(id); }
        TempData["Flash"] = $"Đơn #{id} đã hoàn tất.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostShipOrderAsync(int id, string carrier, string trackingNumber)
    {
        if (string.IsNullOrWhiteSpace(carrier) || string.IsNullOrWhiteSpace(trackingNumber))
        {
            Error = "Vui lòng nhập đầy đủ đơn vị vận chuyển và mã vận đơn.";
            return await OnGetAsync(id);
        }
        var res = await api.ShipOrderAsync(id, carrier.Trim(), trackingNumber.Trim());
        if (!res.Ok) { Error = res.Error; return await OnGetAsync(id); }
        TempData["Flash"] = $"Đã cập nhật vận đơn cho đơn #{id}.";
        return RedirectToPage(new { id });
    }

    public static string PaymentMethodLabel(string method) => method switch
    {
        "ChobayPay" => "Ví ChobayPay",
        "CashOnDelivery" => "Thanh toán khi nhận hàng (COD)",
        _ => method,
    };

    public static string RatingLabel(string rating) => rating switch
    {
        "Positive" => "Tích cực",
        "Neutral" => "Trung lập",
        "Negative" => "Tiêu cực",
        _ => rating,
    };

    public static string RatingIcon(string rating) => rating switch
    {
        "Positive" => "bi-emoji-smile-fill",
        "Neutral" => "bi-emoji-neutral-fill",
        "Negative" => "bi-emoji-frown-fill",
        _ => "bi-star-fill",
    };

    public static string RatingBadgeClass(string rating) => rating switch
    {
        "Positive" => "bg-success-subtle text-success border border-success-subtle",
        "Neutral" => "bg-secondary-subtle text-secondary border border-secondary-subtle",
        "Negative" => "bg-danger-subtle text-danger border border-danger-subtle",
        _ => "bg-light text-dark border",
    };
}
