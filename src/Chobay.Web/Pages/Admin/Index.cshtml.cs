using System.Security.Claims;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Admin;

public class IndexModel(ChobayApiClient api) : PageModel
{
    public const int PermViewDashboard    = 1 << 0; // 1
    public const int PermModerateListings = 1 << 1; // 2
    public const int PermManageUsers      = 1 << 2; // 4
    public const int PermViewAllOrders    = 1 << 3; // 8
    public const int PermResolveDisputes  = 1 << 4; // 16
    public const int PermManageAdmins     = 1 << 6; // 64

    public int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public int PermissionMask => int.TryParse(User.FindFirstValue(WebClaims.Permissions), out var p) ? p : 0;
    public bool HasViewDashboard    => (PermissionMask & PermViewDashboard) == PermViewDashboard;
    public bool HasModerateListings => (PermissionMask & PermModerateListings) == PermModerateListings;
    public bool HasManageUsers      => (PermissionMask & PermManageUsers) == PermManageUsers;
    public bool HasViewAllOrders    => (PermissionMask & PermViewAllOrders) == PermViewAllOrders;
    public bool HasConfirmTransfer  => HasViewAllOrders && (PermissionMask & PermResolveDisputes) == PermResolveDisputes;
    public bool HasManageAdmins     => (PermissionMask & PermManageAdmins) == PermManageAdmins;

    public string RoleTitle => AdminRoleLabel(PermissionMask);

    public static string AdminRoleLabel(int perm) => perm switch
    {
        0 => "Thành viên",
        127 => "Quản trị toàn quyền",
        _ when (perm & PermManageUsers) != 0 && (perm & PermModerateListings) != 0 && (perm & PermViewAllOrders) != 0 => "Quản trị vận hành",
        _ when (perm & PermModerateListings) != 0 => "Kiểm duyệt viên",
        _ when (perm & 16) != 0 => "Hỗ trợ & Khiếu nại",
        _ when (perm & PermViewDashboard) != 0 => "Giám sát viên",
        _ => "Nhân sự quản trị",
    };

    public List<string> PermissionNames
    {
        get
        {
            var names = new[]
            {
                "Tổng quan hệ thống",
                "Kiểm duyệt tin đăng",
                "Quản lý người dùng",
                "Xem toàn bộ đơn hàng",
                "Giải quyết khiếu nại",
                "Thông báo toàn sàn",
                "Quản lý phân quyền",
            };
            var list = new List<string>();
            for (var i = 0; i < names.Length; i++)
            {
                if ((PermissionMask & (1 << i)) != 0) list.Add(names[i]);
            }
            return list;
        }
    }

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

    [BindProperty(SupportsGet = true)] public string? OrderStatus { get; set; }

    public AdminDashboardDto? Dashboard { get; set; }
    public List<AdminUserDto> Users { get; set; } = [];
    public List<AdminListingDto> Listings { get; set; } = [];
    public List<OrderSummaryDto> Orders { get; set; } = [];
    public string? Error { get; set; }

    public string? NormalizedOrderStatus =>
        OrderStatusTabs.Any(t => t.Code is not null && string.Equals(t.Code, OrderStatus, StringComparison.OrdinalIgnoreCase))
            ? OrderStatusTabs.First(t => t.Code is not null && string.Equals(t.Code, OrderStatus, StringComparison.OrdinalIgnoreCase)).Code
            : null;

    public List<OrderSummaryDto> FilteredOrders =>
        NormalizedOrderStatus is null
            ? Orders
            : Orders.Where(o => o.Status == NormalizedOrderStatus).ToList();

    public int CountOrdersByStatus(string? code) =>
        code is null ? Orders.Count : Orders.Count(o => o.Status == code);

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostLockUserAsync(int id)
    {
        var res = await api.LockUserAsync(id);
        if (!res.Ok) { Error = res.Error; await LoadAsync(); return Page(); }
        TempData["Flash"] = $"Đã khoá tài khoản #{id}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUnlockUserAsync(int id)
    {
        var res = await api.UnlockUserAsync(id);
        if (!res.Ok) { Error = res.Error; await LoadAsync(); return Page(); }
        TempData["Flash"] = $"Đã mở khoá tài khoản #{id}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostHideListingAsync(int id)
    {
        var res = await api.HideAdminListingAsync(id);
        if (!res.Ok) { Error = res.Error; await LoadAsync(); return Page(); }
        TempData["Flash"] = $"Đã ẩn tin đăng #{id} khỏi sàn.";
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        if (HasViewDashboard)
        {
            var d = await api.GetAdminDashboardAsync();
            if (d.Ok) Dashboard = d.Data;
            else Error ??= d.Error;
        }

        if (HasManageUsers)
        {
            var u = await api.GetAdminUsersAsync();
            if (u.Ok && u.Data is not null) Users = u.Data;
            else Error ??= u.Error;
        }

        if (HasModerateListings)
        {
            var l = await api.GetAdminListingsAsync();
            if (l.Ok && l.Data is not null) Listings = l.Data;
            else Error ??= l.Error;
        }

        if (HasViewAllOrders)
        {
            var o = await api.GetAdminOrdersAsync();
            if (o.Ok && o.Data is not null) Orders = o.Data;
            else Error ??= o.Error;
        }
    }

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
