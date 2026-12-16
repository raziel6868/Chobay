using Chobay.Domain.Common;

namespace Chobay.Domain.Admin;

// ============================================================================
// LÁT 3 – NGƯỜI 3 (Sau bán hàng & Quản trị)
// Bài giảng của thầy: lưu phân quyền bằng BITMASK trong một cột INT.
// Mỗi quyền chiếm đúng 1 bit; một người có nhiều quyền = OR các bit lại.
// ============================================================================

[Flags]
public enum AdminPermission
{
    None             = 0,
    ViewDashboard    = 1 << 0, //  1  – xem dashboard thống kê
    ModerateListings = 1 << 1, //  2  – ẩn/hiện tin đăng vi phạm
    ManageUsers      = 1 << 2, //  4  – khoá/mở khoá tài khoản
    ViewAllOrders    = 1 << 3, //  8  – xem mọi đơn hàng trong hệ thống
    ResolveDisputes  = 1 << 4, // 16  – phân xử khiếu nại / trả hàng
    Broadcast        = 1 << 5, // 32  – gửi thông báo toàn hệ thống
    ManageAdmins     = 1 << 6, // 64  – cấp/thu hồi quyền admin khác
}

public static class Permissions
{
    /// <summary>Tất cả các bit hợp lệ = 127 (0111 1111).</summary>
    public const AdminPermission All = (AdminPermission)127;

    // Các "gói quyền" (preset) theo loại admin mà đề yêu cầu (monitor, support...).
    public const AdminPermission Monitor    = AdminPermission.ViewDashboard | AdminPermission.ViewAllOrders;                                    //  9
    public const AdminPermission Moderator  = AdminPermission.ViewDashboard | AdminPermission.ModerateListings | AdminPermission.ManageUsers;    //  7
    public const AdminPermission Support    = AdminPermission.ViewDashboard | AdminPermission.ViewAllOrders | AdminPermission.ResolveDisputes;   // 25
    public const AdminPermission SuperAdmin = All;                                                                                               // 127

    /// <summary>
    /// true nếu <paramref name="granted"/> chứa TẤT CẢ các bit của <paramref name="required"/>.
    /// Quy ước: required = None luôn trả về true.
    /// </summary>
    public static bool HasAll(AdminPermission granted, AdminPermission required)
        => (granted & required) == required;

    /// <summary>true nếu có ÍT NHẤT MỘT bit chung. required = None trả về false.</summary>
    public static bool HasAny(AdminPermission granted, AdminPermission required)
        => (granted & required) != AdminPermission.None;

    /// <summary>Cấp thêm quyền (bật bit). Cấp lại quyền đã có thì không đổi gì.</summary>
    public static AdminPermission Grant(AdminPermission granted, AdminPermission permission)
        => granted | permission;

    /// <summary>Thu hồi quyền (tắt bit). Thu hồi quyền chưa có thì không đổi gì.</summary>
    public static AdminPermission Revoke(AdminPermission granted, AdminPermission permission)
        => granted & ~permission;

    /// <summary>Giá trị hợp lệ khi KHÔNG có bit nào nằm ngoài <see cref="All"/> (vd 128, -1 là không hợp lệ).</summary>
    public static bool IsValid(AdminPermission value)
        => ((int)value & ~(int)All) == 0;

    /// <summary>
    /// Tách giá trị thành danh sách quyền đơn, theo thứ tự bit tăng dần.
    /// Vd 25 → [ViewDashboard, ViewAllOrders, ResolveDisputes]. Ném DomainException "permission.invalid" nếu !IsValid.
    /// </summary>
    public static IReadOnlyList<AdminPermission> Decompose(AdminPermission value)
    {
        if (!IsValid(value))
            throw new DomainException("permission.invalid", "Giá trị bitmask quyền không hợp lệ");

        var list = new List<AdminPermission>();
        for (var bit = 1; bit <= (int)All; bit <<= 1)
        {
            var flag = (AdminPermission)bit;
            if ((value & flag) == flag)
                list.Add(flag);
        }
        return list;
    }
}
