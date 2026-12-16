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
    public HashSet<int> InitialSelectedListingIds { get; private set; } = [];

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

    public async Task<IActionResult> OnPostCheckoutAsync(List<int> selectedListingIds, decimal? expectedTotal)
    {
        var distinctIds = selectedListingIds?.Distinct().Where(id => id > 0).ToList() ?? [];
        if (distinctIds.Count == 0)
        {
            Error = "Vui lòng chọn ít nhất 1 sản phẩm trong giỏ để đặt hàng.";
            await LoadAsync();
            return Page();
        }

        if (SelectedAddressId <= 0)
        {
            Error = "Vui lòng chọn địa chỉ giao hàng.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CheckoutAsync(SelectedAddressId, distinctIds, expectedTotal);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        var created = res.Data ?? [];
        TempData["Flash"] = $"Đặt hàng thành công {created.Count} đơn hàng! Các sản phẩm chưa chọn vẫn được giữ nguyên trong giỏ hàng. Vui lòng mở chi tiết đơn để quét mã VietQR chuyển khoản trong vòng 15 phút.";
        return RedirectToPage("/Orders/Index", new { Status = "PendingPayment" });
    }

    private async Task LoadAsync()
    {
        var cartRes = await api.GetCartAsync();
        if (cartRes.Ok && cartRes.Data is not null)
            Cart = cartRes.Data;
        else if (!cartRes.Ok)
            Error ??= cartRes.Error;

        var validLines = Cart.Groups
            .SelectMany(g => g.Items)
            .Where(i => i.IsPurchasable && i.Quantity <= i.AvailableStock)
            .ToList();

        if (BuyNow.HasValue)
        {
            BuyNowLine = Cart.Groups
                .SelectMany(g => g.Items)
                .FirstOrDefault(i => i.ListingId == BuyNow.Value);
        }

        if (BuyNowLine is { IsPurchasable: true } bn && bn.Quantity <= bn.AvailableStock)
        {
            InitialSelectedListingIds = [bn.ListingId];
        }
        else
        {
            InitialSelectedListingIds = validLines.Select(i => i.ListingId).ToHashSet();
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
