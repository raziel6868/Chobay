using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Chobay.Domain.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Chobay.Api.Auth;

public class JwtClaimNames
{
    public string UserId { get; set; } = JwtRegisteredClaimNames.Sub;
    public string Email { get; set; } = JwtRegisteredClaimNames.Email;
    public string Name { get; set; } = "name";
    public string Permissions { get; set; } = "perm";
    public string SellerVerified { get; set; } = "seller_verified";
}

public class JwtOptions
{
    public string Issuer { get; set; } = "chobay-api";
    public string Audience { get; set; } = "chobay-web";
    /// <summary>Key ký JWT (>= 32 ký tự). Có thể cấu hình trong appsettings.json hoặc user-secrets cho production.</summary>
    public string Key { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 60;
    public JwtClaimNames Claims { get; set; } = new();
}

/// <summary>Tên các claim tự định nghĩa trong JWT, nạp từ cấu hình Jwt:Claims trong appsettings.json.</summary>
public static class ChobayClaims
{
    public static string UserId { get; private set; } = JwtRegisteredClaimNames.Sub;
    public static string Email { get; private set; } = JwtRegisteredClaimNames.Email;
    public static string Name { get; private set; } = "name";
    /// <summary>Bitmask quyền admin (int). 0 = người dùng thường.</summary>
    public static string Permissions { get; private set; } = "perm";
    public static string SellerVerified { get; private set; } = "seller_verified";

    public static void Configure(JwtClaimNames claims)
    {
        if (!string.IsNullOrWhiteSpace(claims.UserId)) UserId = claims.UserId;
        if (!string.IsNullOrWhiteSpace(claims.Email)) Email = claims.Email;
        if (!string.IsNullOrWhiteSpace(claims.Name)) Name = claims.Name;
        if (!string.IsNullOrWhiteSpace(claims.Permissions)) Permissions = claims.Permissions;
        if (!string.IsNullOrWhiteSpace(claims.SellerVerified)) SellerVerified = claims.SellerVerified;
    }
}

public record AccessToken(string Token, DateTime ExpiresAtUtc);

public class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JwtOptions _opt = options.Value;

    public AccessToken Create(User user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_opt.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(ChobayClaims.UserId, user.Id.ToString()),
            new(ChobayClaims.Email, user.Email),
            new(ChobayClaims.Name, user.DisplayName),
            new(ChobayClaims.Permissions, ((int)user.AdminPermissions).ToString()),
            new(ChobayClaims.SellerVerified, user.IsSellerVerified ? "true" : "false"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(_opt.Issuer, _opt.Audience, claims, notBefore: now, expires: expires, signingCredentials: creds);
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id người dùng hiện tại lấy từ claim "sub" của JWT. LUÔN dùng cái này, KHÔNG nhận userId từ client.</summary>
    public static int GetUserId(this ClaimsPrincipal user)
        => int.Parse(user.FindFirstValue(ChobayClaims.UserId) ?? throw new InvalidOperationException("Thiếu claim sub"));

    public static Domain.Admin.AdminPermission GetPermissions(this ClaimsPrincipal user)
        => (Domain.Admin.AdminPermission)int.Parse(user.FindFirstValue(ChobayClaims.Permissions) ?? "0");

    public static bool IsSellerVerified(this ClaimsPrincipal user)
        => user.FindFirstValue(ChobayClaims.SellerVerified) == "true";
}
