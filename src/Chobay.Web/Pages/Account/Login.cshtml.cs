using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Account;

public class LoginModel(ChobayApiClient api) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Nhập mật khẩu"), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? Error { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var res = await api.LoginAsync(Email, Password);
        if (!res.Ok) { Error = res.Error; return Page(); }

        var login = res.Data!;
        // Cất JWT vào cookie của Web; các lần gọi API sau, BearerTokenHandler sẽ lấy ra gắn vào header.
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, login.User.Id.ToString()),
            new(ClaimTypes.Name, login.User.DisplayName),
            new(ClaimTypes.Email, login.User.Email),
            new(WebClaims.Permissions, login.User.AdminPermissions.ToString()),
            new(WebClaims.SellerVerified, login.User.IsSellerVerified ? "true" : "false"),
            new(WebClaims.AccessToken, login.AccessToken),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { ExpiresUtc = login.ExpiresAtUtc, IsPersistent = false });

        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/");
    }
}
