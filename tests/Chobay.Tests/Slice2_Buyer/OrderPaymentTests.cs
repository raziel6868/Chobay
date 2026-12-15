using Chobay.Domain.Orders;

namespace Chobay.Tests.Slice2_Buyer;

/// <summary>BR-CHK-02, BR-PAY-01, BR-ORD-01, BR-ORD-02 – Tạo đơn, thanh toán, huỷ, quá hạn.</summary>
public class OrderPaymentTests
{
    private static readonly DateTime Now = TestTime.Now;

    private static readonly OrderDraft Shop7Draft = new(
        SellerId: 7,
        Lines: [new CheckoutLine(1, 7, "Áo", 100_000m, 2, 30_000m), new CheckoutLine(3, 7, "Quần", 150_000m, 1, 25_000m)],
        Subtotal: 350_000m, ShippingFee: 30_000m, Total: 380_000m);

    private static Order WithStatus(OrderStatus s) => new() { Id = 1, BuyerId = 42, SellerId = 7, Status = s, Total = 380_000m, CreatedAtUtc = Now };

    // ---------------------------------------------------------------- tạo đơn (snapshot)
    [Fact]
    public void BR_CHK_02_order_snapshots_prices_titles_and_address_from_the_draft()
    {
        var o = Order.CreateFromDraft(buyerId: 42, Shop7Draft, "An, 0901000001, Cầu Giấy, Hà Nội", Now);

        Assert.Equal(OrderStatus.PendingPayment, o.Status);
        Assert.Equal(42, o.BuyerId);
        Assert.Equal(7, o.SellerId);
        Assert.Equal(350_000m, o.Subtotal);
        Assert.Equal(30_000m, o.ShippingFee);
        Assert.Equal(380_000m, o.Total);
        Assert.Equal("An, 0901000001, Cầu Giấy, Hà Nội", o.ShippingAddress);
        Assert.Equal(Now, o.CreatedAtUtc);
        Assert.Equal(2, o.Items.Count);
        Assert.Equal((1, "Áo", 100_000m, 2), (o.Items[0].ListingId, o.Items[0].TitleSnapshot, o.Items[0].UnitPrice, o.Items[0].Quantity));
        Assert.Equal((3, "Quần", 150_000m, 1), (o.Items[1].ListingId, o.Items[1].TitleSnapshot, o.Items[1].UnitPrice, o.Items[1].Quantity));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BR_CHK_02_order_requires_shipping_address(string address)
        => DomainAssert.Throws("order.address_required", () => Order.CreateFromDraft(42, Shop7Draft, address, Now));

    // ---------------------------------------------------------------- máy trạng thái (phần Người 2)
    [Theory]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Paid, Actor.System, true)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Paid, Actor.Buyer, false)]   // buyer không tự đánh dấu đã trả tiền
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Cancelled, Actor.Buyer, true)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Cancelled, Actor.System, true)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Cancelled, Actor.Seller, false)]
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled, Actor.Seller, true)]
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled, Actor.Admin, true)]
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled, Actor.Buyer, false)]        // đã trả tiền thì buyer không tự huỷ
    [InlineData(OrderStatus.Paid, OrderStatus.PendingPayment, Actor.System, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Paid, Actor.System, false)]
    public void BR_ORD_01_payment_and_cancellation_transitions(OrderStatus from, OrderStatus to, Actor actor, bool expected)
        => Assert.Equal(expected, OrderStateMachine.CanTransition(from, to, actor));

    [Fact]
    public void BR_ORD_01_ensure_throws_invalid_transition()
        => DomainAssert.Throws("order.invalid_transition",
            () => OrderStateMachine.EnsureCanTransition(OrderStatus.Cancelled, OrderStatus.Paid, Actor.System));

    // ---------------------------------------------------------------- thanh toán
    [Fact]
    public void BR_PAY_01_mark_paid_moves_to_paid_and_records_time()
    {
        var o = WithStatus(OrderStatus.PendingPayment);
        o.MarkPaid(Now.AddMinutes(3));
        Assert.Equal(OrderStatus.Paid, o.Status);
        Assert.Equal(Now.AddMinutes(3), o.PaidAtUtc);
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public void BR_PAY_01_cannot_pay_order_that_is_not_pending(OrderStatus status)
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(status).MarkPaid(Now));

    [Fact]
    public void BR_PAY_01_exact_amount_is_payable()
        => PaymentRules.EnsurePayable(WithStatus(OrderStatus.PendingPayment), 380_000m);

    [Theory]
    [InlineData("379999.99")]
    [InlineData("380000.001")]
    [InlineData("1")]
    public void BR_PAY_01_amount_different_from_order_total_is_rejected(string amount)
        => DomainAssert.Throws("payment.amount_mismatch",
            () => PaymentRules.EnsurePayable(WithStatus(OrderStatus.PendingPayment), decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void BR_PAY_01_already_paid_order_is_not_payable_even_with_correct_amount()
        => DomainAssert.Throws("payment.order_not_payable", () => PaymentRules.EnsurePayable(WithStatus(OrderStatus.Paid), 380_000m));

    // ---------------------------------------------------------------- huỷ đơn
    [Fact]
    public void BR_ORD_02_buyer_cancels_pending_order_with_reason()
    {
        var o = WithStatus(OrderStatus.PendingPayment);
        o.Cancel(Actor.Buyer, "Đặt nhầm", Now.AddMinutes(1));
        Assert.Equal(OrderStatus.Cancelled, o.Status);
        Assert.Equal("Đặt nhầm", o.CancelReason);
        Assert.Equal(Now.AddMinutes(1), o.CancelledAtUtc);
    }

    [Fact]
    public void BR_ORD_02_seller_can_cancel_paid_order()
    {
        var o = WithStatus(OrderStatus.Paid);
        o.Cancel(Actor.Seller, "Hết hàng thật", Now);
        Assert.Equal(OrderStatus.Cancelled, o.Status);
    }

    [Fact]
    public void BR_ORD_02_buyer_cannot_cancel_after_paying()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.Paid).Cancel(Actor.Buyer, "Đổi ý", Now));

    [Fact]
    public void BR_ORD_02_shipped_order_cannot_be_cancelled_even_by_admin()
        => DomainAssert.Throws("order.invalid_transition", () => WithStatus(OrderStatus.Shipped).Cancel(Actor.Admin, "Lý do", Now));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BR_ORD_02_cancel_requires_a_reason(string reason)
        => DomainAssert.Throws("order.reason_required", () => WithStatus(OrderStatus.PendingPayment).Cancel(Actor.Buyer, reason, Now));

    // ---------------------------------------------------------------- quá hạn thanh toán
    [Theory]
    [InlineData(OrderStatus.PendingPayment, 0, false)]
    [InlineData(OrderStatus.PendingPayment, 899, false)]  // 14 phút 59 giây
    [InlineData(OrderStatus.PendingPayment, 900, true)]   // đúng 15 phút
    [InlineData(OrderStatus.PendingPayment, 3600, true)]
    [InlineData(OrderStatus.Paid, 3600, false)]
    [InlineData(OrderStatus.Cancelled, 3600, false)]
    public void BR_ORD_02_pending_order_expires_after_window(OrderStatus status, int secondsLater, bool expected)
        => Assert.Equal(expected, PaymentExpiryPolicy.IsExpired(WithStatus(status), Now.AddSeconds(secondsLater), TimeSpan.FromMinutes(15)));
}
