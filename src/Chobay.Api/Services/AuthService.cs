using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Chobay.Api.Services;

public interface IAuthService
{
    Task<UserDto> RegisterAsync(RegisterRequest req);
    Task<User> AuthenticateAsync(LoginRequest req);
    Task<UserDto?> GetMeAsync(int userId);
}

public class AuthService(
    IUserRepository users,
    IPasswordHasher<User> hasher,
    TimeProvider clock) : IAuthService
{
    /// <summary>
    /// Đăng ký tài khoản mới. Tài khoản mới luôn là người dùng thường (chưa xác minh bán hàng, không có quyền admin).
    /// </summary>
    public async Task<UserDto> RegisterAsync(RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await users.EmailExistsAsync(email))
            throw new DomainException("auth.email_taken", "Email đã được sử dụng");

        var user = new User
        {
            Email = email,
            DisplayName = req.DisplayName.Trim(),
            IsSellerVerified = false,
            AdminPermissions = AdminPermission.None,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, req.Password);

        await users.AddAsync(user);
        await users.SaveChangesAsync();
        return ToDto(user);
    }

    public async Task<User> AuthenticateAsync(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(email);

        // Cùng một thông báo cho "sai email" và "sai mật khẩu" để không lộ email nào đã tồn tại.
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            throw new DomainException("auth.invalid_credentials", "Email hoặc mật khẩu không đúng");

        if (user.IsLocked)
            throw new DomainException("auth.locked", "Tài khoản đã bị khoá");

        return user;
    }

    public async Task<UserDto?> GetMeAsync(int userId)
    {
        var user = await users.FindByIdAsync(userId);
        return user is null ? null : ToDto(user);
    }

    public static UserDto ToDto(User u)
        => new(u.Id, u.Email, u.DisplayName, u.IsSellerVerified, (int)u.AdminPermissions);
}
