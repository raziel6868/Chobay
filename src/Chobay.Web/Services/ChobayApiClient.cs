using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Web.Services;

/// <summary>Tên claim lưu trong cookie của Web.</summary>
public static class WebClaims
{
    public const string AccessToken = "access_token";
    public const string Permissions = "perm";
    public const string SellerVerified = "seller_verified";
}

/// <summary>Gắn "Authorization: Bearer &lt;JWT&gt;" vào MỌI request Web gửi sang API (nếu người dùng đã đăng nhập).</summary>
public class BearerTokenHandler(IHttpContextAccessor http) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var token = http.HttpContext?.User.FindFirstValue(WebClaims.AccessToken);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(request, ct);
    }
}

/// <summary>Kết quả gọi API: hoặc có dữ liệu, hoặc có ProblemDetails (lỗi 4xx/5xx).</summary>
public record ApiResult<T>(T? Data, ProblemDetails? Problem, HttpStatusCode Status)
{
    public bool Ok => Problem is null;
    /// <summary>Thông báo lỗi thân thiện để hiển thị trên trang.</summary>
    public string? Error => Problem?.Title ?? (Ok ? null : $"Lỗi {(int)Status}");
}

// ---- DTO dùng chung (khớp với API) ----
public record UserDto(int Id, string Email, string DisplayName, bool IsSellerVerified, int AdminPermissions);
public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

/// <summary>
/// Client gọi Chobay.Api. Mỗi lát thêm method của mình vào đây (hoặc tách partial class theo lát).
/// </summary>
public class ChobayApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ApiResult<LoginResponse>> LoginAsync(string email, string password)
        => PostAsync<LoginResponse>("api/auth/login", new { email, password });

    public Task<ApiResult<UserDto>> RegisterAsync(string email, string password, string displayName)
        => PostAsync<UserDto>("api/auth/register", new { email, password, displayName });

    // ------------------------------------------------------------ helper chung
    public async Task<ApiResult<T>> GetAsync<T>(string url)
        => await ReadAsync<T>(await http.GetAsync(url));

    public async Task<ApiResult<T>> PostAsync<T>(string url, object? body, IDictionary<string, string>? headers = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        foreach (var (k, v) in headers ?? new Dictionary<string, string>()) req.Headers.Add(k, v);
        return await ReadAsync<T>(await http.SendAsync(req));
    }

    public async Task<ApiResult<T>> PutAsync<T>(string url, object? body)
        => await ReadAsync<T>(await http.PutAsJsonAsync(url, body));

    public async Task<ApiResult<T>> DeleteAsync<T>(string url)
        => await ReadAsync<T>(await http.DeleteAsync(url));

    private static async Task<ApiResult<T>> ReadAsync<T>(HttpResponseMessage res)
    {
        if (res.IsSuccessStatusCode)
        {
            var data = res.StatusCode == HttpStatusCode.NoContent || res.Content.Headers.ContentLength == 0
                ? default
                : await res.Content.ReadFromJsonAsync<T>(Json);
            return new ApiResult<T>(data, null, res.StatusCode);
        }
        ProblemDetails? pd = null;
        try { pd = await res.Content.ReadFromJsonAsync<ProblemDetails>(Json); } catch (Exception) { /* body không phải JSON */ }
        return new ApiResult<T>(default, pd ?? new ProblemDetails { Status = (int)res.StatusCode, Title = res.ReasonPhrase }, res.StatusCode);
    }
}
