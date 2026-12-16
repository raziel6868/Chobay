using System.Security.Claims;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Listings;

public class DetailModel(ChobayApiClient api) : PageModel
{
    public ListingDetailDto? Listing { get; set; }
    public FeedbackSummaryDto? SellerFeedback { get; set; }
    public string? Error { get; set; }

    public int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public bool IsOwnListing => Listing is not null && CurrentUserId > 0 && Listing.SellerId == CurrentUserId;
    public int InCartQuantity { get; set; }
    public int RemainingAddable => Listing is null ? 0 : Math.Max(0, Listing.Quantity - InCartQuantity);

    [BindProperty] public int Quantity { get; set; } = 1;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var res = await api.GetListingAsync(id);
        if (!res.Ok || res.Data is null)
            return NotFound();

        Listing = res.Data;
        var fbRes = await api.GetSellerFeedbackSummaryAsync(Listing.SellerId);
        if (fbRes.Ok) SellerFeedback = fbRes.Data;

        if (User.Identity?.IsAuthenticated == true && !IsOwnListing)
        {
            var cartRes = await api.GetCartAsync();
            if (cartRes.Ok && cartRes.Data is not null)
            {
                InCartQuantity = cartRes.Data.Groups
                    .SelectMany(g => g.Items)
                    .Where(i => i.ListingId == id)
                    .Sum(i => i.Quantity);
            }
        }

        return Page();
    }

    public Task<IActionResult> OnPostAddToCartAsync(int id)
        => AddLineToCartAsync(id, goToCart: false);

    public Task<IActionResult> OnPostBuyNowAsync(int id)
        => AddLineToCartAsync(id, goToCart: true);

    private async Task<IActionResult> AddLineToCartAsync(int id, bool goToCart)
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Listings/Detail", new { id }) });

        if (Quantity < 1)
        {
            Error = "Số lượng phải ít nhất là 1.";
            return await OnGetAsync(id);
        }

        var res = await api.AddToCartAsync(id, Quantity);
        if (!res.Ok)
        {
            Error = res.Error;
            return await OnGetAsync(id);
        }

        if (goToCart)
        {
            TempData["Flash"] = "Đã thêm sản phẩm vào giỏ hàng — mời bạn chọn địa chỉ và đặt hàng ngay.";
            return RedirectToPage("/Cart/Index", new { buyNow = id });
        }

        TempData["Flash"] = $"Đã thêm {Quantity} sản phẩm vào giỏ hàng.";
        TempData["FlashCartLink"] = "1";
        return RedirectToPage(new { id });
    }

    public static string ConditionLabel(string condition) => condition switch
    {
        "New" => "Mới 100%",
        "Used" => "Đã qua sử dụng",
        "Refurbished" => "Tân trang",
        "ForParts" => "Linh kiện / Sửa chữa",
        _ => condition,
    };

    public static string StatusLabel(string status, bool isActive = true) => status switch
    {
        "Published" => isActive ? "Đang bán" : "Tạm ngừng",
        "Active" => "Đang bán",
        "Paused" => "Tạm ngừng",
        "Draft" => "Bản nháp",
        "Ended" => "Đã kết thúc",
        "Hidden" => "Đã ẩn",
        _ => status,
    };

    public static int? DiscountPercent(decimal? currentPrice, decimal? previousPrice)
    {
        if (currentPrice is null || previousPrice is null || previousPrice <= currentPrice || previousPrice <= 0)
            return null;
        var pct = (int)Math.Round((previousPrice.Value - currentPrice.Value) / previousPrice.Value * 100m, MidpointRounding.AwayFromZero);
        return Math.Max(1, pct);
    }
}
