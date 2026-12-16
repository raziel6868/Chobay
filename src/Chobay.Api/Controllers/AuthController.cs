using Chobay.Api.Auth;
using Chobay.Api.DTOs;
using Chobay.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Chobay.Api.Controllers;

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService, TokenService tokens) : ControllerBase
{
    /// <summary>
    /// Đăng ký. Tài khoản mới LUÔN là người dùng thường: chưa xác minh bán hàng, không có quyền admin.
    /// </summary>
    [HttpPost("register")]
    public async Task<ActionResult<UserDto>> Register(RegisterRequest req)
    {
        var user = await authService.RegisterAsync(req);
        return CreatedAtAction(nameof(Me), null, user);
    }

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var user = await authService.AuthenticateAsync(req);
        var token = tokens.Create(user);
        return new LoginResponse(token.Token, token.ExpiresAtUtc, AuthService.ToDto(user));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await authService.GetMeAsync(User.GetUserId());
        return user is null ? NotFound() : user;
    }
}
