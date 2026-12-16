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

    // ------------------------------------------------------------ Lát 1: Danh mục & Tin đăng
    public Task<ApiResult<List<CategoryDto>>> GetCategoriesAsync()
        => GetAsync<List<CategoryDto>>("api/categories");

    public Task<ApiResult<ODataResponse<ListingODataDto>>> QueryListingsODataAsync(string queryString)
        => GetAsync<ODataResponse<ListingODataDto>>($"odata/Listings?{queryString}");

    public Task<ApiResult<ListingDetailDto>> GetListingAsync(int id)
        => GetAsync<ListingDetailDto>($"api/listings/{id}");

    public Task<ApiResult<List<SellerListingDto>>> GetSellerListingsAsync()
        => GetAsync<List<SellerListingDto>>("api/seller/listings");

    public Task<ApiResult<CreateListingResponse>> CreateListingAsync(
        int categoryId, string title, string? description, string condition, decimal price, int quantity, decimal shippingFee)
        => PostAsync<CreateListingResponse>("api/listings", new { categoryId, title, description, condition, price, quantity, shippingFee });

    public Task<ApiResult<object>> PublishListingAsync(int id) => PostAsync<object>($"api/listings/{id}/publish", null);
    public Task<ApiResult<object>> PauseListingAsync(int id)   => PostAsync<object>($"api/listings/{id}/pause", null);
    public Task<ApiResult<object>> ResumeListingAsync(int id)  => PostAsync<object>($"api/listings/{id}/resume", null);
    public Task<ApiResult<object>> EndListingAsync(int id)     => PostAsync<object>($"api/listings/{id}/end", null);

    public Task<ApiResult<object>> ChangeListingPriceAsync(int id, decimal price, DateTime effectiveFromUtc)
        => PostAsync<object>($"api/listings/{id}/prices", new { price, effectiveFromUtc });

    // ------------------------------------------------------------ Lát 2: Địa chỉ, Giỏ hàng, Checkout, Thanh toán
    public Task<ApiResult<List<AddressDto>>> GetAddressesAsync()
        => GetAsync<List<AddressDto>>("api/addresses");

    public Task<ApiResult<AddressDto>> CreateAddressAsync(string fullName, string phone, string line, string city, bool isDefault)
        => PostAsync<AddressDto>("api/addresses", new { fullName, phone, line, city, isDefault });

    public Task<ApiResult<CartDto>> GetCartAsync()
        => GetAsync<CartDto>("api/cart");

    public Task<ApiResult<object>> AddToCartAsync(int listingId, int quantity)
        => PostAsync<object>("api/cart/items", new { listingId, quantity });

    public Task<ApiResult<object>> UpdateCartItemAsync(int listingId, int quantity)
        => PutAsync<object>($"api/cart/items/{listingId}", new { quantity });

    public Task<ApiResult<object>> RemoveCartItemAsync(int listingId)
        => DeleteAsync<object>($"api/cart/items/{listingId}");

    public Task<ApiResult<List<CheckoutOrderDto>>> CheckoutAsync(int addressId)
        => PostAsync<List<CheckoutOrderDto>>("api/checkout", new { addressId });

    public Task<ApiResult<PayResponse>> PayOrderAsync(int orderId, string method, string idempotencyKey)
        => PostAsync<PayResponse>($"api/orders/{orderId}/pay", new { method },
            new Dictionary<string, string> { ["Idempotency-Key"] = idempotencyKey });

    public Task<ApiResult<object>> CancelOrderAsync(int orderId, string reason)
        => PostAsync<object>($"api/orders/{orderId}/cancel", new { reason });

    // ------------------------------------------------------------ Lát 2 & 3: Đơn hàng, Giao hàng, Feedback, Báo cáo
    public Task<ApiResult<List<OrderSummaryDto>>> GetMyOrdersAsync()
        => GetAsync<List<OrderSummaryDto>>("api/orders");

    public Task<ApiResult<OrderDetailDto>> GetOrderAsync(int id)
        => GetAsync<OrderDetailDto>($"api/orders/{id}");

    public Task<ApiResult<List<OrderSummaryDto>>> GetSellerOrdersAsync(string? status = null)
        => GetAsync<List<OrderSummaryDto>>(string.IsNullOrWhiteSpace(status) ? "api/seller/orders" : $"api/seller/orders?status={Uri.EscapeDataString(status)}");

    public Task<ApiResult<object>> ShipOrderAsync(int id, string carrier, string trackingNumber)
        => PostAsync<object>($"api/orders/{id}/ship", new { carrier, trackingNumber });

    public Task<ApiResult<object>> ConfirmDeliveryAsync(int id)
        => PostAsync<object>($"api/orders/{id}/confirm-delivery", null);

    public Task<ApiResult<object>> CompleteOrderAsync(int id)
        => PostAsync<object>($"api/orders/{id}/complete", null);

    public Task<ApiResult<object>> LeaveFeedbackAsync(int orderId, string rating, string? comment)
        => PostAsync<object>($"api/orders/{orderId}/feedback", new { rating, comment });

    public Task<ApiResult<FeedbackSummaryDto>> GetSellerFeedbackSummaryAsync(int sellerId)
        => GetAsync<FeedbackSummaryDto>($"api/sellers/{sellerId}/feedback-summary");

    public Task<ApiResult<List<SalesReportRowDto>>> GetSalesReportAsync(DateTime? from = null, DateTime? to = null)
        => GetAsync<List<SalesReportRowDto>>(BuildSalesReportUrl(from, to));

    public async Task<ApiResult<byte[]>> GetSalesReportCsvAsync(DateTime? from = null, DateTime? to = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BuildSalesReportUrl(from, to));
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));
        var res = await http.SendAsync(req);
        if (res.IsSuccessStatusCode)
            return new ApiResult<byte[]>(await res.Content.ReadAsByteArrayAsync(), null, res.StatusCode);

        ProblemDetails? pd = null;
        try { pd = await res.Content.ReadFromJsonAsync<ProblemDetails>(Json); } catch (Exception) { }
        return new ApiResult<byte[]>(null, pd ?? new ProblemDetails { Status = (int)res.StatusCode, Title = res.ReasonPhrase }, res.StatusCode);
    }

    private static string BuildSalesReportUrl(DateTime? from, DateTime? to)
    {
        var qs = new List<string>();
        if (from is not null) qs.Add($"from={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"))}");
        if (to is not null) qs.Add($"to={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"))}");
        return qs.Count == 0 ? "api/seller/sales-report" : $"api/seller/sales-report?{string.Join("&", qs)}";
    }

    // ------------------------------------------------------------ Lát 3: Quản trị
    public Task<ApiResult<AdminDashboardDto>> GetAdminDashboardAsync()
        => GetAsync<AdminDashboardDto>("api/admin/dashboard");

    public Task<ApiResult<List<AdminUserDto>>> GetAdminUsersAsync()
        => GetAsync<List<AdminUserDto>>("api/admin/users");

    public Task<ApiResult<object>> LockUserAsync(int id)
        => PostAsync<object>($"api/admin/users/{id}/lock", null);

    public Task<ApiResult<object>> UnlockUserAsync(int id)
        => PostAsync<object>($"api/admin/users/{id}/unlock", null);

    public Task<ApiResult<List<AdminListingDto>>> GetAdminListingsAsync()
        => GetAsync<List<AdminListingDto>>("api/admin/listings");

    public Task<ApiResult<object>> HideAdminListingAsync(int id)
        => PostAsync<object>($"api/admin/listings/{id}/hide", null);

    public Task<ApiResult<List<OrderSummaryDto>>> GetAdminOrdersAsync()
        => GetAsync<List<OrderSummaryDto>>("api/admin/orders");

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
