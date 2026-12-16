using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Tests.Integration;

/// <summary>Phần nền (đã làm xong, phải luôn XANH): đăng ký, đăng nhập, JWT.</summary>
[Collection("api")]
public class AuthApiTests(ApiFactory api)
{
    [Fact]
    public async Task Login_with_seeded_account_returns_jwt_and_user_info()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = "an.nguyenvan98@gmail.com", password = "Chobay@123" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await HttpAssert.Json(res);
        Assert.False(string.IsNullOrEmpty(json.GetProperty("accessToken").GetString()));
        Assert.Equal("an.nguyenvan98@gmail.com", json.GetProperty("user").GetProperty("email").GetString());
        Assert.False(json.GetProperty("user").TryGetProperty("passwordHash", out _)); // không bao giờ lộ hash
    }

    [Fact]
    public async Task Wrong_password_returns_401_with_problem_code()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = "an.nguyenvan98@gmail.com", password = "sai-mat-khau" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("auth.invalid_credentials", await HttpAssert.ProblemCode(res));
    }

    [Fact]
    public async Task Me_requires_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().GetAsync("/api/auth/me")).StatusCode);

        var client = await api.LoginAs("techcorner.vn@gmail.com");
        var me = await HttpAssert.Json(await client.GetAsync("/api/auth/me"));
        Assert.Equal("techcorner.vn@gmail.com", me.GetProperty("email").GetString());
        Assert.True(me.GetProperty("isSellerVerified").GetBoolean());
    }

    [Fact]
    public async Task Register_then_login_works_and_password_is_hashed_in_db()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "khachhang.moi@gmail.com", password = "MatKhau@1", displayName = "Người mới" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        await api.LoginAs("khachhang.moi@gmail.com", "MatKhau@1");
        var hash = await api.Db(db => db.Users.Where(u => u.Email == "khachhang.moi@gmail.com").Select(u => u.PasswordHash).SingleAsync());
        Assert.DoesNotContain("MatKhau@1", hash);
    }

    [Fact]
    public async Task Register_cannot_self_assign_admin_or_seller_verification()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/register",
            new { email = "nguoidung.la@gmail.com", password = "MatKhau@1", displayName = "Hacker", adminPermissions = 127, isSellerVerified = true });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var user = await api.Db(db => db.Users.SingleAsync(u => u.Email == "nguoidung.la@gmail.com"));
        Assert.Equal(0, (int)user.AdminPermissions);
        Assert.False(user.IsSellerVerified);
    }

    [Fact]
    public async Task Duplicate_email_returns_409()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "AN.NGUYENVAN98@gmail.com", password = "MatKhau@1", displayName = "Trùng" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("auth.email_taken", await HttpAssert.ProblemCode(res));
    }

    [Fact]
    public async Task Invalid_register_body_returns_400_validation_problem()
    {
        var res = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "khong-phai-email", password = "123", displayName = "" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
