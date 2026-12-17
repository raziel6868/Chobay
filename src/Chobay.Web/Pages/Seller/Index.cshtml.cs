using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Seller;

public class IndexModel(ChobayApiClient api) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Tab { get; set; } = "listings";
    [BindProperty(SupportsGet = true)] public string? OrderStatusFilter { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }

    public static readonly (string? Code, string Label)[] OrderStatusTabs =
    [
        (null, "Tất cả"),
        ("PendingPayment", "Chờ thanh toán"),
        ("Paid", "Chờ giao hàng"),
        ("Shipped", "Đang vận chuyển"),
        ("Delivered", "Đã giao hàng"),
        ("Completed", "Hoàn thành"),
        ("Cancelled", "Đã huỷ"),
    ];

    public List<CategoryDto> Categories { get; set; } = [];
    public List<SellerListingDto> Listings { get; set; } = [];
    public List<OrderSummaryDto> AllSellerOrders { get; set; } = [];
    public List<OrderSummaryDto> SellerOrders { get; set; } = [];
    public List<SalesReportRowDto> ReportRows { get; set; } = [];
    public string? Error { get; set; }

    public string? NormalizedOrderStatus =>
        OrderStatusTabs.Any(t => t.Code is not null && string.Equals(t.Code, OrderStatusFilter, StringComparison.OrdinalIgnoreCase))
            ? OrderStatusTabs.First(t => t.Code is not null && string.Equals(t.Code, OrderStatusFilter, StringComparison.OrdinalIgnoreCase)).Code
            : null;

    public int CountOrdersByStatus(string? code) =>
        code is null ? AllSellerOrders.Count : AllSellerOrders.Count(o => o.Status == code);

    public bool IsSellerVerified => User.FindFirstValue(WebClaims.SellerVerified) == "true";

    public int ActiveListingsCount => Listings.Count(l => l.Status == "Published" && l.IsActive);
    public int TotalListingsCount => Listings.Count;
    public int TotalStockQuantity => Listings.Where(l => l.Status != "Ended").Sum(l => l.Quantity);

    [BindProperty] public CreateListingInput NewListing { get; set; } = new();
    [BindProperty] public List<IFormFile> NewListingImages { get; set; } = [];

    public class CreateListingInput
    {
        public int CategoryId { get; set; }
        [Required] public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string Condition { get; set; } = "Used";
        public decimal Price { get; set; } = 100_000m;
        public int Quantity { get; set; } = 1;
        public decimal ShippingFee { get; set; } = 20_000m;
    }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostCreateListingAsync()
    {
        Tab = "listings";
        if (PriceDisplay.ValidateSellerVndPrice(NewListing.Price) is { } priceErr)
        {
            Error = priceErr;
            await LoadAsync();
            return Page();
        }
        if (NewListing.ShippingFee < 0 || NewListing.ShippingFee > 50_000_000m || decimal.Truncate(NewListing.ShippingFee) != NewListing.ShippingFee)
        {
            Error = "Phí vận chuyển VND phải là số nguyên từ 0 đ đến 50,000,000 đ.";
            await LoadAsync();
            return Page();
        }

        var validFiles = NewListingImages.Where(f => f.Length > 0).ToList();
        if (validFiles.Count == 0)
        {
            Error = "Vui lòng tải lên ít nhất 1 ảnh sản phẩm (tối đa 5 ảnh, định dạng JPG/PNG/WebP).";
            await LoadAsync();
            return Page();
        }
        if (validFiles.Count > 5)
        {
            Error = "Mỗi sản phẩm chỉ được tải lên tối đa 5 ảnh.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CreateListingAsync(
            NewListing.CategoryId,
            NewListing.Title,
            NewListing.Description,
            NewListing.Condition,
            NewListing.Price,
            NewListing.Quantity,
            NewListing.ShippingFee);

        if (!res.Ok || res.Data is null)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        var uploadRes = await api.UploadListingImagesAsync(res.Data.Id, validFiles);
        if (!uploadRes.Ok)
        {
            Error = $"Đã tạo bản nháp #{res.Data.Id} nhưng tải ảnh thất bại: {uploadRes.Error}. Vui lòng tải lại ảnh hợp lệ ở danh sách bên dưới.";
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã tạo bản nháp sản phẩm #{res.Data.Id} kèm {validFiles.Count} ảnh. Bạn có thể bấm \"Đăng bán\" khi sẵn sàng.";
        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostUploadImagesAsync(int id, List<IFormFile> files)
    {
        Tab = "listings";
        var validFiles = files.Where(f => f.Length > 0).ToList();
        if (validFiles.Count == 0)
        {
            Error = "Vui lòng chọn ít nhất 1 ảnh hợp lệ để tải lên.";
            await LoadAsync();
            return Page();
        }

        var res = await api.UploadListingImagesAsync(id, validFiles);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã tải thêm {validFiles.Count} ảnh cho tin đăng #{id}.";
        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostDeleteImageAsync(int id, int imageId)
    {
        Tab = "listings";
        var res = await api.DeleteListingImageAsync(id, imageId);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã xoá ảnh của tin đăng #{id}.";
        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostLifecycleAsync(int id, string actionName)
    {
        Tab = "listings";
        var res = actionName switch
        {
            "publish" => await api.PublishListingAsync(id),
            "pause"   => await api.PauseListingAsync(id),
            "resume"  => await api.ResumeListingAsync(id),
            "end"     => await api.EndListingAsync(id),
            _         => null,
        };

        if (res is null)
        {
            Error = "Thao tác vòng đời sản phẩm không hợp lệ.";
            await LoadAsync();
            return Page();
        }

        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        var actionLabel = actionName switch
        {
            "publish" => "đăng bán",
            "pause"   => "tạm ngừng bán",
            "resume"  => "mở bán lại",
            "end"     => "kết thúc",
            _         => actionName,
        };
        TempData["Flash"] = $"Đã {actionLabel} tin đăng #{id}.";
        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostChangePriceAsync(int id, decimal price, DateTime? effectiveFromLocal, int futureScheduledCount = 0)
    {
        Tab = "listings";
        if (PriceDisplay.ValidateSellerVndPrice(price) is { } priceErr)
        {
            Error = priceErr;
            await LoadAsync();
            return Page();
        }

        DateTime? when = effectiveFromLocal is null
            ? null
            : VietnamTime.ToUtcFromVietnam(effectiveFromLocal.Value);

        var res = await api.ChangeListingPriceAsync(id, price, when);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        if (when is null && futureScheduledCount > 0)
        {
            TempData["Flash"] = $"Đã cập nhật giá mới {price:N0} đ cho tin #{id}. Lưu ý: sản phẩm vẫn còn {futureScheduledCount} lịch hẹn giá sắp tới — hãy bấm Huỷ nếu không muốn giá tự đổi sau này.";
        }
        else if (when is null)
        {
            TempData["Flash"] = $"Đã cập nhật giá mới {price:N0} đ cho tin #{id}.";
        }
        else
        {
            TempData["Flash"] = $"Đã hẹn giờ cập nhật giá {price:N0} đ cho tin #{id} (áp dụng từ {VietnamTime.Format(when.Value)} giờ VN).";
        }

        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostCancelScheduledPriceAsync(int id, string effectiveFromUtc)
    {
        Tab = "listings";
        if (!DateTime.TryParse(effectiveFromUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))
        {
            Error = "Mốc thời gian hẹn giá không hợp lệ.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CancelScheduledPriceAsync(id, parsed);
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã huỷ lịch hẹn giá của tin #{id}.";
        return RedirectToPage(new { Tab = "listings" });
    }

    public async Task<IActionResult> OnPostShipOrderAsync(int orderId, string carrier, string trackingNumber)
    {
        Tab = "orders";
        if (string.IsNullOrWhiteSpace(carrier) || string.IsNullOrWhiteSpace(trackingNumber))
        {
            Error = "Vui lòng nhập đầy đủ đơn vị vận chuyển và mã vận đơn.";
            await LoadAsync();
            return Page();
        }

        var res = await api.ShipOrderAsync(orderId, carrier.Trim(), trackingNumber.Trim());
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã cập nhật vận đơn cho đơn #{orderId}.";
        var nextFilter = string.Equals(NormalizedOrderStatus, "Paid", StringComparison.OrdinalIgnoreCase)
            ? "Shipped"
            : NormalizedOrderStatus;
        return RedirectToPage(new { Tab = "orders", OrderStatusFilter = nextFilter });
    }

    public async Task<IActionResult> OnPostCancelOrderAsync(int orderId, string reason)
    {
        Tab = "orders";
        if (string.IsNullOrWhiteSpace(reason))
        {
            Error = "Vui lòng nhập lý do huỷ đơn.";
            await LoadAsync();
            return Page();
        }

        var res = await api.CancelOrderAsync(orderId, reason.Trim());
        if (!res.Ok)
        {
            Error = res.Error;
            await LoadAsync();
            return Page();
        }

        TempData["Flash"] = $"Đã huỷ đơn #{orderId} và hoàn lại tồn kho.";
        var nextFilter = string.Equals(NormalizedOrderStatus, "Paid", StringComparison.OrdinalIgnoreCase)
            ? "Cancelled"
            : NormalizedOrderStatus;
        return RedirectToPage(new { Tab = "orders", OrderStatusFilter = nextFilter });
    }

    public async Task<IActionResult> OnGetDownloadCsvAsync(DateTime? from, DateTime? to)
    {
        var res = await api.GetSalesReportCsvAsync(from, to);
        if (!res.Ok || res.Data is null)
        {
            TempData["Flash"] = $"Không tải được báo cáo CSV: {res.Error}";
            return RedirectToPage(new { Tab = "report", From = from, To = to });
        }

        return File(res.Data, "text/csv; charset=utf-8", "sales-report.csv");
    }

    private async Task LoadAsync()
    {
        var catRes = await api.GetCategoriesAsync();
        if (catRes.Ok && catRes.Data is not null)
        {
            Categories = catRes.Data;
            if (NewListing.CategoryId == 0 && Categories.Count > 0)
                NewListing.CategoryId = Categories[0].Id;
        }

        // Luôn tải danh sách tin đăng để hiển thị chính xác 3 thẻ tóm tắt trên đầu trang ở mọi tab.
        var listRes = await api.GetSellerListingsAsync();
        if (listRes.Ok && listRes.Data is not null)
            Listings = listRes.Data;

        if (Tab == "orders")
        {
            var ordRes = await api.GetSellerOrdersAsync(null);
            if (ordRes.Ok && ordRes.Data is not null)
            {
                AllSellerOrders = ordRes.Data;
                SellerOrders = NormalizedOrderStatus is null
                    ? AllSellerOrders
                    : AllSellerOrders.Where(o => o.Status == NormalizedOrderStatus).ToList();
            }
            else Error ??= ordRes.Error;
        }
        else if (Tab == "report")
        {
            if (From.HasValue && To.HasValue && From > To)
            {
                Error = "Ngày bắt đầu không được lớn hơn ngày kết thúc.";
                ReportRows = [];
            }
            else
            {
                var repRes = await api.GetSalesReportAsync(From, To);
                if (repRes.Ok && repRes.Data is not null) ReportRows = repRes.Data;
                else Error ??= repRes.Error;
            }
        }
        else
        {
            Tab = "listings";
            if (!listRes.Ok)
                Error ??= listRes.Error;
        }
    }

    public static string ConditionLabel(string condition) => condition switch
    {
        "New"         => "Mới 100%",
        "Used"        => "Đã qua SD",
        "Refurbished" => "Tân trang",
        "ForParts"    => "Linh kiện / Sửa chữa",
        _             => condition,
    };

    public static string ListingStatusLabel(string status) => status switch
    {
        "Published" => "Đang đăng",
        "Draft"     => "Bản nháp",
        "Ended"     => "Đã kết thúc",
        _           => status,
    };

    public static string ListingStatusBadge(string status) => status switch
    {
        "Published" => "bg-success-subtle text-success border border-success-subtle",
        "Draft"     => "bg-warning-subtle text-warning-emphasis border border-warning-subtle",
        "Ended"     => "bg-secondary-subtle text-secondary border border-secondary-subtle",
        _           => "bg-light text-dark border",
    };

    public static string OrderStatusLabel(string status) => status switch
    {
        "PendingPayment" => "Chờ thanh toán",
        "Paid"           => "Chờ giao hàng",
        "Shipped"        => "Đang vận chuyển",
        "Delivered"      => "Đã giao hàng",
        "Completed"      => "Hoàn thành",
        "Cancelled"      => "Đã huỷ",
        _                => status,
    };

    public static string OrderStatusBadge(string status) => status switch
    {
        "PendingPayment" => "bg-warning-subtle text-warning-emphasis border border-warning-subtle",
        "Paid"           => "bg-info-subtle text-info-emphasis border border-info-subtle",
        "Shipped"        => "bg-primary-subtle text-primary border border-primary-subtle",
        "Delivered"      => "bg-success-subtle text-success border border-success-subtle",
        "Completed"      => "bg-dark text-white",
        "Cancelled"      => "bg-secondary-subtle text-secondary border border-secondary-subtle",
        _                => "bg-light text-dark border",
    };
}
