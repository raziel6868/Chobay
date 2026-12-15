using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Chobay.Domain.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Chobay.Api.Auth;

public class JwtOptions
{
    public string Issuer { get; set; } = "chobay-api";
    public string Audience { get; set; } = "chobay-web";
    /// <summary>KHÔNG ghi trong appsettings. Đặt bằng: dotnet user-secrets set "Jwt:Key" "..." (xem README).</summary>
    public string Key { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 60;
}

/// <summary>Tên các claim tự định nghĩa trong JWT.</summary>
public static class ChobayClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Name = "name";
    /// <summary>Bitmask quyền admin (int). 0 = người dùng thường.</summary>
    public const string Permissions = "perm";
    public const string SellerVerified = "seller_verified";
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
