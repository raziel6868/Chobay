using Chobay.Domain.Admin;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;

namespace Chobay.Tests.Slice3_PostSale;

/// <summary>BR-ORD-03 – Giao hàng, nhận hàng, hoàn tất; chống IDOR; tự hoàn tất.</summary>
public class FulfilmentTests
{
    private static readonly DateTime Now = TestTime.Now;
    private const int BuyerId = 42, SellerId = 7, StrangerId = 99;

    private static Order WithStatus(OrderStatus s, DateTime? deliveredAt = null)
        => new() { Id = 1, BuyerId = BuyerId, SellerId = SellerId, Status = s, DeliveredAtUtc = deliveredAt, CreatedAtUtc = Now.AddDays(-10) };

    // ---------------------------------------------------------------- máy trạng thái (phần Người 3)
    [Theory]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped, Actor.Seller, true)]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped, Actor.Buyer, false)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered, Actor.Buyer, true)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered, Actor.System, true)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered, Actor.Seller, false)] // seller không tự xác nhận "khách đã nhận"
    [InlineData(OrderStatus.Delivered, OrderStatus.Completed, Actor.Buyer, true)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Completed, Actor.System, true)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Completed, Actor.Admin, false)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Shipped, Actor.Seller, false)] // chưa trả tiền không được giao
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled, Actor.Admin, false)]
    [InlineData(OrderStatus.Completed, OrderStatus.Cancelled, Actor.Admin, false)]
    public void BR_ORD_03_fulfilment_transitions(OrderStatus from, OrderStatus to, Actor actor, bool expected)
        => Assert.Equal(expected, OrderStateMachine.CanTransition(from, to, actor));

    // ---------------------------------------------------------------- giao hàng
    [Fact]
    public void BR_ORD_03_seller_ships_paid_order_with_tracking()
    {
        var o = WithStatus(OrderStatus.Paid);
        o.MarkShipped("GHN", "GHN123456", Now);
        Assert.Equal(OrderStatus.Shipped, o.Status);
        Assert.Equal("GHN", o.Carrier);
        Assert.Equal("GHN123456", o.TrackingNumber);
        Assert.Equal(Now, o.ShippedAtUtc);
    }

    [Theory]
    [InlineData("GHN", "")]
    [InlineData("", "GHN123")]
    [InlineData(" ", " ")]
    public void BR_ORD_03_shipping_requires_carrier_and_tracking_number(string carrier, string tracking)
        => DomainAssert.Throws("order.tracking_required", () => WithStatus(OrderStatus.Paid).MarkShipped(carrier, tracking, Now));

    [Fact]
    public void BR_ORD_03_cannot_ship_unpaid_order()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.PendingPayment).MarkShipped("GHN", "1", Now));

    // ---------------------------------------------------------------- nhận hàng / hoàn tất
    [Fact]
    public void BR_ORD_03_buyer_confirms_delivery()
    {
        var o = WithStatus(OrderStatus.Shipped);
        o.ConfirmDelivered(Actor.Buyer, Now);
        Assert.Equal(OrderStatus.Delivered, o.Status);
        Assert.Equal(Now, o.DeliveredAtUtc);
    }

    [Fact]
    public void BR_ORD_03_seller_cannot_confirm_delivery()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.Shipped).ConfirmDelivered(Actor.Seller, Now));

    [Fact]
    public void BR_ORD_03_cannot_confirm_delivery_before_shipping()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.Paid).ConfirmDelivered(Actor.Buyer, Now));

    [Fact]
    public void BR_ORD_03_system_completes_delivered_order()
    {
        var o = WithStatus(OrderStatus.Delivered, Now.AddDays(-7));
        o.Complete(Actor.System, Now);
        Assert.Equal(OrderStatus.Completed, o.Status);
        Assert.Equal(Now, o.CompletedAtUtc);
    }

    [Fact]
    public void BR_ORD_03_cannot_complete_before_delivery()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.Shipped).Complete(Actor.Buyer, Now));

    // ---------------------------------------------------------------- tự hoàn tất sau hạn đổi trả
    private static readonly DateTime Dec01 = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(OrderStatus.Delivered, "2026-12-08T07:59:59Z", false)] // còn 1 giây
    [InlineData(OrderStatus.Delivered, "2026-12-08T08:00:00Z", true)]  // đúng 7 ngày
    [InlineData(OrderStatus.Completed, "2026-12-20T00:00:00Z", false)] // đã hoàn tất rồi
    [InlineData(OrderStatus.Shipped, "2026-12-20T00:00:00Z", false)]
    public void BR_ORD_03_auto_complete_after_return_window(OrderStatus status, string now, bool expected)
        => Assert.Equal(expected, AutoCompletePolicy.ShouldAutoComplete(
            WithStatus(status, Dec01), DateTime.Parse(now, null, System.Globalization.DateTimeStyles.AdjustToUniversal), TimeSpan.FromDays(7)));

    // ---------------------------------------------------------------- chống IDOR
    [Theory]
    [InlineData(BuyerId, 0, true)]
    [InlineData(SellerId, 0, true)]
    [InlineData(StrangerId, 0, false)]
    [InlineData(StrangerId, 9, true)]    // Monitor có ViewAllOrders
    [InlineData(StrangerId, 7, false)]   // Moderator không có ViewAllOrders
    [InlineData(StrangerId, 16, false)]  // chỉ có ResolveDisputes
    public void BR_ORD_03_only_buyer_seller_or_admin_with_view_all_orders_can_view(int userId, int perms, bool expected)
        => Assert.Equal(expected, OrderAccessPolicy.CanView(WithStatus(OrderStatus.Paid), userId, (AdminPermission)perms));
}
