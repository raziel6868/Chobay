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
    public string? Error
    {
        get
        {
            if (Ok) return null;

            var validationErrors = ExtractValidationErrors();
            if (!string.IsNullOrWhiteSpace(validationErrors))
                return validationErrors;

            var statusCode = Problem?.Status ?? (int)Status;
            var title = Problem?.Title;
            if (!string.IsNullOrWhiteSpace(title) && !IsGenericTitle(title))
                return title;

            return statusCode switch
            {
                401 => "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
                403 => "Bạn không có quyền thực hiện thao tác này.",
                404 => "Không tìm thấy dữ liệu yêu cầu.",
                429 => "Thao tác quá nhanh. Vui lòng đợi 1 phút rồi thử lại.",
                503 => "Không thể kết nối tới máy chủ API. Vui lòng thử lại sau.",
                _ => !string.IsNullOrWhiteSpace(title) ? title : $"Lỗi {statusCode}",
            };
        }
    }

    private string? ExtractValidationErrors()
    {
        if (Problem?.Extensions is null || !Problem.Extensions.TryGetValue("errors", out var errorsObj) || errorsObj is null)
            return null;

        var messages = new List<string>();
        if (errorsObj is JsonElement el && el.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in el.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in prop.Value.EnumerateArray())
                    {
                        var msg = item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString();
                        if (!string.IsNullOrWhiteSpace(msg))
                            messages.Add(string.IsNullOrWhiteSpace(prop.Name) ? msg : $"{prop.Name}: {msg}");
                    }
                }
                else if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var msg = prop.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(msg))
                        messages.Add(string.IsNullOrWhiteSpace(prop.Name) ? msg : $"{prop.Name}: {msg}");
                }
            }
        }
        else if (errorsObj is IDictionary<string, string[]> dict)
        {
            foreach (var (field, errs) in dict)
            {
                foreach (var msg in errs)
                {
                    if (!string.IsNullOrWhiteSpace(msg))
                        messages.Add(string.IsNullOrWhiteSpace(field) ? msg : $"{field}: {msg}");
                }
            }
        }

        return messages.Count > 0 ? string.Join(" ", messages) : null;
    }

    private static bool IsGenericTitle(string title) => title.Trim() switch
    {
        "One or more validation errors occurred." => true,
        "Bad Request" => true,
        "Unauthorized" => true,
        "Forbidden" => true,
        "Not Found" => true,
        "Conflict" => true,
        "Too Many Requests" => true,
        "Internal Server Error" => true,
        "Service Unavailable" => true,
        _ => false,
    };
}

// ---- DTO dùng chung (khớp với API) ----
public record UserDto(int Id, string Email, string DisplayName, bool IsSellerVerified, int AdminPermissions);
public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

/// <summary>
/// Client gọi Chobay.Api cho các nghiệp vụ danh mục, tin đăng, giỏ hàng, đơn hàng và quản trị.
/// </summary>
public class ChobayApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ApiResult<LoginResponse>> LoginAsync(string email, string password)
        => PostAsync<LoginResponse>("api/auth/login", new { email, password });

    public Task<ApiResult<UserDto>> RegisterAsync(string email, string password, string displayName)
        => PostAsync<UserDto>("api/auth/register", new { email, password, displayName });

    // ------------------------------------------------------------ Danh mục & Tin đăng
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

    public Task<ApiResult<object>> ChangeListingPriceAsync(int id, decimal price, DateTime? effectiveFromUtc)
        => PostAsync<object>($"api/listings/{id}/prices", new { price, effectiveFromUtc });

    public Task<ApiResult<object>> CancelScheduledPriceAsync(int listingId, DateTime effectiveFromUtc)
    {
        var utc = effectiveFromUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(effectiveFromUtc, DateTimeKind.Utc)
            : effectiveFromUtc.ToUniversalTime();
        return DeleteAsync<object>($"api/listings/{listingId}/prices?effectiveFromUtc={Uri.EscapeDataString(utc.ToString("O"))}");
    }

    public async Task<ApiResult<List<ListingImageDto>>> UploadListingImagesAsync(int listingId, IEnumerable<IFormFile> files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var file in files)
        {
            if (file.Length <= 0) continue;
            var content = new StreamContent(file.OpenReadStream());
            if (!string.IsNullOrWhiteSpace(file.ContentType))
                content.Headers.ContentType = MediaTypeHeaderValue.Parse(file.ContentType);
            form.Add(content, "files", file.FileName);
        }

        return await SendAndReadAsync<List<ListingImageDto>>(() => http.PostAsync($"api/listings/{listingId}/images", form));
    }

    public Task<ApiResult<object>> DeleteListingImageAsync(int listingId, int imageId)
        => DeleteAsync<object>($"api/listings/{listingId}/images/{imageId}");

    public async Task<(byte[] Bytes, string ContentType)?> GetUploadedListingImageAsync(string fileName, CancellationToken ct = default)
    {
        using var res = await SendSafeAsync(() => http.GetAsync($"api/uploads/listings/{Uri.EscapeDataString(fileName)}", ct));
        if (res is null || !res.IsSuccessStatusCode)
            return null;

        var bytes = await res.Content.ReadAsByteArrayAsync(ct);
        var contentType = res.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return (bytes, contentType);
    }

    // ------------------------------------------------------------ Giỏ hàng & Thanh toán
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

    public Task<ApiResult<List<CheckoutOrderDto>>> CheckoutAsync(int addressId, List<int>? listingIds = null, decimal? expectedTotal = null)
        => PostAsync<List<CheckoutOrderDto>>("api/checkout", new { addressId, listingIds, expectedTotal });

    public Task<ApiResult<PayResponse>> PayOrderAsync(int orderId, string method, string idempotencyKey)
        => PostAsync<PayResponse>($"api/orders/{orderId}/pay", new { method },
            new Dictionary<string, string> { ["Idempotency-Key"] = idempotencyKey });

    public Task<ApiResult<PayResponse>> ConfirmBankTransferAsync(int orderId, string bankTransactionId, decimal receivedAmount)
        => PostAsync<PayResponse>($"api/admin/orders/{orderId}/confirm-transfer", new { bankTransactionId, receivedAmount });

    public Task<ApiResult<object>> CancelOrderAsync(int orderId, string reason)
        => PostAsync<object>($"api/orders/{orderId}/cancel", new { reason });

    // ------------------------------------------------------------ Đơn hàng & Đánh giá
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
        using var res = await SendSafeAsync(() => http.SendAsync(req));
        if (res is null)
            return ServiceUnavailableResult<byte[]>();
        if (res.IsSuccessStatusCode)
            return new ApiResult<byte[]>(await res.Content.ReadAsByteArrayAsync(), null, res.StatusCode);

        var raw = await res.Content.ReadAsStringAsync();
        return new ApiResult<byte[]>(null, ParseProblemDetails(raw, res), res.StatusCode);
    }

    private static string BuildSalesReportUrl(DateTime? from, DateTime? to)
    {
        var qs = new List<string>();
        if (from is not null)
        {
            var fromUtc = VietnamTime.DateStartUtc(from.Value);
            qs.Add($"from={Uri.EscapeDataString(fromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"))}");
        }
        if (to is not null)
        {
            var toUtc = to.Value.TimeOfDay == TimeSpan.Zero
                ? VietnamTime.DateEndUtc(to.Value)
                : VietnamTime.ToUtcFromVietnam(to.Value);
            qs.Add($"to={Uri.EscapeDataString(toUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"))}");
        }
        return qs.Count == 0 ? "api/seller/sales-report" : $"api/seller/sales-report?{string.Join("&", qs)}";
    }

    // ------------------------------------------------------------ Quản trị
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
    public Task<ApiResult<T>> GetAsync<T>(string url)
        => SendAndReadAsync<T>(() => http.GetAsync(url));

    public async Task<ApiResult<T>> PostAsync<T>(string url, object? body, IDictionary<string, string>? headers = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        foreach (var (k, v) in headers ?? new Dictionary<string, string>()) req.Headers.Add(k, v);
        return await SendAndReadAsync<T>(() => http.SendAsync(req));
    }

    public Task<ApiResult<T>> PutAsync<T>(string url, object? body)
        => SendAndReadAsync<T>(() => http.PutAsJsonAsync(url, body));

    public Task<ApiResult<T>> DeleteAsync<T>(string url)
        => SendAndReadAsync<T>(() => http.DeleteAsync(url));

    private static async Task<HttpResponseMessage?> SendSafeAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            return await send();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private static ApiResult<T> ServiceUnavailableResult<T>()
        => new(default,
            new ProblemDetails { Status = 503, Title = "Không thể kết nối tới máy chủ API. Vui lòng thử lại sau." },
            HttpStatusCode.ServiceUnavailable);

    private static async Task<ApiResult<T>> SendAndReadAsync<T>(Func<Task<HttpResponseMessage>> send)
    {
        using var res = await SendSafeAsync(send);
        if (res is null)
            return ServiceUnavailableResult<T>();
        return await ReadAsync<T>(res);
    }

    private static async Task<ApiResult<T>> ReadAsync<T>(HttpResponseMessage res)
    {
        var raw = await res.Content.ReadAsStringAsync();
        if (res.IsSuccessStatusCode)
        {
            var data = res.StatusCode == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(raw)
                ? default
                : JsonSerializer.Deserialize<T>(raw, Json);
            return new ApiResult<T>(data, null, res.StatusCode);
        }

        return new ApiResult<T>(default, ParseProblemDetails(raw, res), res.StatusCode);
    }

    private static ProblemDetails ParseProblemDetails(string raw, HttpResponseMessage res)
    {
        ProblemDetails? pd = null;
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try { pd = JsonSerializer.Deserialize<ProblemDetails>(raw, Json); } catch (Exception) { /* body không phải JSON */ }
        }
        return pd ?? new ProblemDetails { Status = (int)res.StatusCode, Title = res.ReasonPhrase };
    }
}
