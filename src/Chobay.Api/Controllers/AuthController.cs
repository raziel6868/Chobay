using System.ComponentModel.DataAnnotations;
using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Admin;
using Chobay.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(100)] string DisplayName);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record UserDto(int Id, string Email, string DisplayName, bool IsSellerVerified, int AdminPermissions);

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

[ApiController]
[Route("api/auth")]
public class AuthController(ChobayDbContext db, TokenService tokens, IPasswordHasher<User> hasher, TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Đăng ký. Tài khoản mới LUÔN là người dùng thường: chưa xác minh bán hàng, không có quyền admin
    /// (không cho client tự chọn role – lỗi có thật ở một project tham khảo).
    /// </summary>
    [HttpPost("register")]
    public async Task<ActionResult<UserDto>> Register(RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Email đã được sử dụng", extensions: Code("auth.email_taken"));

        var user = new User
        {
            Email = email,
            DisplayName = req.DisplayName.Trim(),
            IsSellerVerified = false,
            AdminPermissions = AdminPermission.None,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, req.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Me), null, ToDto(user));
    }

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
        // Cùng một thông báo cho "sai email" và "sai mật khẩu" để không lộ email nào đã tồn tại.
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Email hoặc mật khẩu không đúng", extensions: Code("auth.invalid_credentials"));
        if (user.IsLocked)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Tài khoản đã bị khoá", extensions: Code("auth.locked"));

        var token = tokens.Create(user);
        return new LoginResponse(token.Token, token.ExpiresAtUtc, ToDto(user));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await db.Users.FindAsync(User.GetUserId());
        return user is null ? NotFound() : ToDto(user);
    }

    private static UserDto ToDto(User u) => new(u.Id, u.Email, u.DisplayName, u.IsSellerVerified, (int)u.AdminPermissions);

    private static Dictionary<string, object?> Code(string code) => new() { ["code"] = code };
}
