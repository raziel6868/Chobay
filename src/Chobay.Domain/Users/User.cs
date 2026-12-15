using Chobay.Domain.Admin;

namespace Chobay.Domain.Users;

/// <summary>
/// Tài khoản. Mô hình C2C: ai cũng có thể mua; chỉ người đã xác minh (IsSellerVerified) mới được đăng bán.
/// Quyền quản trị lưu bằng bitmask trong <see cref="AdminPermissions"/> (0 = người dùng thường).
/// </summary>
public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsSellerVerified { get; set; }
    public AdminPermission AdminPermissions { get; set; }
    public bool IsLocked { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class Address
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Line { get; set; } = "";
    public string City { get; set; } = "";
    public bool IsDefault { get; set; }

    /// <summary>Chuỗi địa chỉ để chụp (snapshot) vào đơn hàng tại thời điểm đặt.</summary>
    public string ToSnapshot() => $"{FullName}, {Phone}, {Line}, {City}";
}
