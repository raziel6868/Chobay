using Chobay.Domain.Admin;

namespace Chobay.Tests.Slice3_PostSale;

/// <summary>
/// BR-ADM-01 – Phân quyền admin bằng bitmask (bài giảng của thầy).
/// Ví dụ chính: 59 = 0011 1011 = 32 + 16 + 8 + 2 + 1.
/// </summary>
public class PermissionsTests
{
    private const AdminPermission V59 = (AdminPermission)59;

    [Fact]
    public void BR_ADM_01_presets_have_the_documented_values()
    {
        Assert.Equal(9, (int)Permissions.Monitor);
        Assert.Equal(7, (int)Permissions.Moderator);
        Assert.Equal(25, (int)Permissions.Support);
        Assert.Equal(127, (int)Permissions.SuperAdmin);
    }

    [Fact]
    public void BR_ADM_01_decompose_59_gives_five_permissions_in_bit_order()
        => Assert.Equal(
            new[] { AdminPermission.ViewDashboard, AdminPermission.ModerateListings, AdminPermission.ViewAllOrders, AdminPermission.ResolveDisputes, AdminPermission.Broadcast },
            Permissions.Decompose(V59));

    [Fact]
    public void BR_ADM_01_decompose_zero_is_empty()
        => Assert.Empty(Permissions.Decompose(AdminPermission.None));

    [Fact]
    public void BR_ADM_01_decompose_rejects_unknown_bits()
        => DomainAssert.Throws("permission.invalid", () => Permissions.Decompose((AdminPermission)128));

    [Theory]
    [InlineData(59, 16, true)]       // có ResolveDisputes
    [InlineData(59, 4, false)]       // không có ManageUsers
    [InlineData(59, 1 | 4, false)]   // có 1 nhưng thiếu 4 → HasAll phải là false
    [InlineData(59, 1 | 8, true)]
    [InlineData(59, 0, true)]        // yêu cầu rỗng luôn thoả
    [InlineData(0, 1, false)]
    [InlineData(127, 64, true)]
    public void BR_ADM_01_has_all_requires_every_bit(int granted, int required, bool expected)
        => Assert.Equal(expected, Permissions.HasAll((AdminPermission)granted, (AdminPermission)required));

    [Theory]
    [InlineData(59, 4 | 32, true)]   // có Broadcast
    [InlineData(59, 4 | 64, false)]  // 59 không có bit 4 và 64
    [InlineData(59, 0, false)]
    public void BR_ADM_01_has_any_requires_at_least_one_bit(int granted, int required, bool expected)
        => Assert.Equal(expected, Permissions.HasAny((AdminPermission)granted, (AdminPermission)required));

    [Fact]
    public void BR_ADM_01_grant_resolve_disputes_to_monitor_gives_support()
    {
        Assert.Equal(Permissions.Support, Permissions.Grant(Permissions.Monitor, AdminPermission.ResolveDisputes)); // 9 | 16 = 25
        Assert.Equal(Permissions.Support, Permissions.Grant(Permissions.Support, AdminPermission.ResolveDisputes)); // cấp lại không đổi
    }

    [Fact]
    public void BR_ADM_01_revoke_resolve_disputes_from_support_gives_monitor()
    {
        Assert.Equal(Permissions.Monitor, Permissions.Revoke(Permissions.Support, AdminPermission.ResolveDisputes)); // 25 → 9
        Assert.Equal(Permissions.Monitor, Permissions.Revoke(Permissions.Monitor, AdminPermission.ManageAdmins));    // thu hồi quyền chưa có
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(127, true)]
    [InlineData(128, false)]
    [InlineData(255, false)]
    [InlineData(-1, false)]
    public void BR_ADM_01_only_known_bits_are_valid(int value, bool expected)
        => Assert.Equal(expected, Permissions.IsValid((AdminPermission)value));

    [Fact]
    public void BR_ADM_01_grant_and_revoke_laws_hold_for_all_128_values_and_every_flag()
    {
        var flags = Enum.GetValues<AdminPermission>().Where(f => f != AdminPermission.None).ToArray();
        Assert.Equal(7, flags.Length);
        for (var v = 0; v <= 127; v++)
        {
            var value = (AdminPermission)v;
            foreach (var f in flags)
            {
                Assert.True(Permissions.HasAll(Permissions.Grant(value, f), f));
                Assert.False(Permissions.HasAll(Permissions.Revoke(value, f), f));
                // các bit KHÁC không bị ảnh hưởng
                Assert.Equal(v & ~(int)f, (int)Permissions.Revoke(value, f));
                Assert.Equal(v | (int)f, (int)Permissions.Grant(value, f));
            }
        }
    }
}
