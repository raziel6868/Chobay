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

    [BindProperty] public int SelectedAddressId { get; set; }
    [BindProperty] public NewAddressInput NewAddress { get; set; } = new();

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
        var res = await api.CreateAddressAsync(NewAddress.FullName, NewAddress.Phone, NewAddress.Line, NewAddress.City, true);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }
        TempData["Flash"] = "Đã thêm địa chỉ giao hàng mới.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCheckoutAsync()
    {
        if (SelectedAddressId <= 0)
        {
            Error = "Vui lòng chọn địa chỉ giao hàng.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CheckoutAsync(SelectedAddressId);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        var created = res.Data ?? [];
        TempData["Flash"] = $"Đặt hàng thành công {created.Count} đơn hàng! Vui lòng thanh toán trong vòng 15 phút.";
        return RedirectToPage("/Orders/Index");
    }

    private async Task LoadAsync()
    {
        var cartRes = await api.GetCartAsync();
        if (cartRes.Ok && cartRes.Data is not null)
            Cart = cartRes.Data;
        else if (!cartRes.Ok)
            Error ??= cartRes.Error;

        var addrRes = await api.GetAddressesAsync();
        if (addrRes.Ok && addrRes.Data is not null)
        {
            Addresses = addrRes.Data;
            if (SelectedAddressId == 0 && Addresses.Count > 0)
                SelectedAddressId = Addresses.FirstOrDefault(a => a.IsDefault)?.Id ?? Addresses[0].Id;
        }
    }
}
