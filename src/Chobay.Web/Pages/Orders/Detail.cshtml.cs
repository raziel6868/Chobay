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

    public static string PaymentMethodLabel(string method) => method switch
    {
        "MockPayPal" => "Ví ChobayPay",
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
