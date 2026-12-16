using System.ComponentModel.DataAnnotations;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Cart;

public class IndexModel(ChobayApiClient api) : PageModel
{
    public CartDto Cart { get; set; } = new([], 0, 0m);
    public List<AddressDto> Addresses { get; set; } = [];
    public string? Error { get; set; }

    [BindProperty(SupportsGet = true)] public int? BuyNow { get; set; }
    [BindProperty] public int SelectedAddressId { get; set; }
    [BindProperty] public NewAddressInput NewAddress { get; set; } = new();

    public CartLineDto? BuyNowLine { get; private set; }
    public string? BuyNowSellerName { get; private set; }

    public class NewAddressInput
    {
        [Required] public string FullName { get; set; } = "";
        [Required] public string Phone { get; set; } = "";
        [Required] public string Line { get; set; } = "";
        [Required] public string City { get; set; } = "";
    }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostUpdateQtyAsync(int listingId, int quantity)
    {
        if (quantity < 1)
        {
            Error = "Số lượng phải ít nhất là 1.";
            await LoadAsync();
            return Page();
        }

        var res = await api.UpdateCartItemAsync(listingId, quantity);
        if (!res.Ok) Error = res.Error;
        else TempData["Flash"] = "Đã cập nhật số lượng.";
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostRemoveAsync(int listingId)
    {
        var res = await api.RemoveCartItemAsync(listingId);
        if (!res.Ok) Error = res.Error;
        else TempData["Flash"] = "Đã xoá sản phẩm khỏi giỏ.";
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAddAddressAsync()
    {
        var fullName = NewAddress.FullName?.Trim() ?? "";
        var phone = NewAddress.Phone?.Trim() ?? "";
        var line = NewAddress.Line?.Trim() ?? "";
        var city = NewAddress.City?.Trim() ?? "";
        if (string.IsNullOrEmpty(fullName) || string.IsNullOrEmpty(phone) || string.IsNullOrEmpty(line) || string.IsNullOrEmpty(city))
        {
            Error = "Vui lòng nhập đầy đủ họ tên, số điện thoại, địa chỉ chi tiết và tỉnh/thành phố.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CreateAddressAsync(fullName, phone, line, city, true);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }
        TempData["Flash"] = "Đã thêm địa chỉ giao hàng mới.";
        return RedirectToPage(new { buyNow = BuyNow });
    }

    public async Task<IActionResult> OnPostCheckoutBuyNowAsync(int listingId, decimal? expectedTotal)
    {
        if (SelectedAddressId <= 0)
        {
            Error = "Vui lòng chọn địa chỉ giao hàng.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CheckoutAsync(SelectedAddressId, [listingId], expectedTotal);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = "Đặt hàng thành công đơn mua ngay! Vui lòng mở chi tiết đơn để quét mã VietQR chuyển khoản trong vòng 15 phút.";
        return RedirectToPage("/Orders/Index");
    }

    public async Task<IActionResult> OnPostCheckoutAsync(decimal? expectedTotal)
    {
        if (SelectedAddressId <= 0)
        {
            Error = "Vui lòng chọn địa chỉ giao hàng.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CheckoutAsync(SelectedAddressId, null, expectedTotal);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        var created = res.Data ?? [];
        TempData["Flash"] = $"Đặt hàng thành công {created.Count} đơn hàng! Vui lòng mở chi tiết đơn để quét mã VietQR chuyển khoản trong vòng 15 phút.";
        return RedirectToPage("/Orders/Index");
    }

    private async Task LoadAsync()
    {
        var cartRes = await api.GetCartAsync();
        if (cartRes.Ok && cartRes.Data is not null)
            Cart = cartRes.Data;
        else if (!cartRes.Ok)
            Error ??= cartRes.Error;

        var totalDistinctLines = Cart.Groups.Sum(g => g.Items.Count);
        if (BuyNow.HasValue && totalDistinctLines > 1)
        {
            foreach (var g in Cart.Groups)
            {
                var found = g.Items.FirstOrDefault(i => i.ListingId == BuyNow.Value);
                if (found is not null)
                {
                    BuyNowLine = found;
                    BuyNowSellerName = g.SellerName;
                    break;
                }
            }
        }

        var addrRes = await api.GetAddressesAsync();
        if (addrRes.Ok && addrRes.Data is not null)
        {
            Addresses = addrRes.Data;
            if (SelectedAddressId == 0 && Addresses.Count > 0)
                SelectedAddressId = Addresses.FirstOrDefault(a => a.IsDefault)?.Id ?? Addresses[0].Id;
        }
    }
}
