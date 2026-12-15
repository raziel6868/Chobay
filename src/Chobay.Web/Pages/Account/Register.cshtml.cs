using System.ComponentModel.DataAnnotations;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Account;

public class RegisterModel(ChobayApiClient api) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Nhập tên hiển thị"), MaxLength(100)]
    public string DisplayName { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Nhập mật khẩu"), MinLength(8, ErrorMessage = "Tối thiểu 8 ký tự"), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [BindProperty, Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp"), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    public string? Error { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var res = await api.RegisterAsync(Email, Password, DisplayName);
        if (!res.Ok) { Error = res.Error; return Page(); }

        TempData["Flash"] = "Đăng ký thành công, mời bạn đăng nhập.";
        return RedirectToPage("/Account/Login");
    }
}
