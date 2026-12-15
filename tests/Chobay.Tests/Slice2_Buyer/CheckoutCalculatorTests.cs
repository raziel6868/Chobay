using Chobay.Domain.Orders;

namespace Chobay.Tests.Slice2_Buyer;

/// <summary>BR-CHK-02 – Tách giỏ thành nhiều đơn theo người bán, tính tiền bằng decimal.</summary>
public class CheckoutCalculatorTests
{
    // Seller 7: Áo 100.000 × 2 (ship 30.000) + Quần 150.000 × 1 (ship 25.000)
    // Seller 3: Sách 50.000 × 1 (ship 20.000)
    private static readonly CheckoutLine Ao   = new(ListingId: 1, SellerId: 7, Title: "Áo",   UnitPrice: 100_000m, Quantity: 2, ShippingFee: 30_000m);
    private static readonly CheckoutLine Sach = new(ListingId: 2, SellerId: 3, Title: "Sách", UnitPrice: 50_000m,  Quantity: 1, ShippingFee: 20_000m);
    private static readonly CheckoutLine Quan = new(ListingId: 3, SellerId: 7, Title: "Quần", UnitPrice: 150_000m, Quantity: 1, ShippingFee: 25_000m);

    [Fact]
    public void BR_CHK_02_cart_with_two_sellers_becomes_two_orders_sorted_by_seller_id()
    {
        var drafts = CheckoutCalculator.Split([Ao, Sach, Quan]);

        Assert.Equal(2, drafts.Count);
        Assert.Equal(3, drafts[0].SellerId);
        Assert.Equal(7, drafts[1].SellerId);
    }

    [Fact]
    public void BR_CHK_02_each_order_has_its_own_subtotal_shipping_and_total()
    {
        var drafts = CheckoutCalculator.Split([Ao, Sach, Quan]);

        var shop3 = drafts[0];
        Assert.Equal(50_000m, shop3.Subtotal);
        Assert.Equal(20_000m, shop3.ShippingFee);
        Assert.Equal(70_000m, shop3.Total);
        Assert.Equal(new[] { Sach }, shop3.Lines);

        var shop7 = drafts[1];
        Assert.Equal(350_000m, shop7.Subtotal);    // 100.000×2 + 150.000×1
        Assert.Equal(30_000m, shop7.ShippingFee);  // combined shipping: lấy phí CAO NHẤT (30.000), không cộng 55.000
        Assert.Equal(380_000m, shop7.Total);
        Assert.Equal(new[] { Ao, Quan }, shop7.Lines);     // giữ thứ tự đầu vào
    }

    [Fact]
    public void BR_CHK_02_decimal_money_has_no_floating_point_error()
    {
        var d = Assert.Single(CheckoutCalculator.Split([new CheckoutLine(9, 1, "Kẹo", 0.10m, 3, 0.20m)]));
        Assert.Equal(0.30m, d.Subtotal);
        Assert.Equal(0.50m, d.Total);
    }

    [Fact]
    public void BR_CHK_02_cents_example()
    {
        var d = Assert.Single(CheckoutCalculator.Split([new CheckoutLine(9, 1, "Cáp", 19.99m, 3, 4.99m)]));
        Assert.Equal(59.97m, d.Subtotal);
        Assert.Equal(4.99m, d.ShippingFee);
        Assert.Equal(64.96m, d.Total);
    }

    [Fact]
    public void BR_CHK_02_free_shipping_items_give_zero_shipping()
    {
        var d = Assert.Single(CheckoutCalculator.Split([new CheckoutLine(9, 1, "A", 10m, 1, 0m), new CheckoutLine(10, 1, "B", 5m, 2, 0m)]));
        Assert.Equal(0m, d.ShippingFee);
        Assert.Equal(20m, d.Total);
    }

    [Fact]
    public void BR_CHK_02_empty_cart_is_rejected()
        => DomainAssert.Throws("cart.empty", () => CheckoutCalculator.Split([]));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BR_CHK_02_quantity_below_one_is_rejected(int qty)
        => DomainAssert.Throws("cart.invalid_quantity", () => CheckoutCalculator.Split([Ao with { Quantity = qty }]));

    [Fact]
    public void BR_CHK_02_same_listing_twice_is_rejected()
        => DomainAssert.Throws("cart.duplicate_listing", () => CheckoutCalculator.Split([Ao, Ao with { Quantity = 1 }]));
}
