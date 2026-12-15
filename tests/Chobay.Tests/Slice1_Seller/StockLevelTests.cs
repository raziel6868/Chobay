using Chobay.Domain.Listings;

namespace Chobay.Tests.Slice1_Seller;

/// <summary>
/// BR-CAT-01 – Tồn kho gộp "số lượng + còn kinh doanh" bằng lật bit (bài giảng của thầy).
/// Mọi giá trị expected được tính TAY theo quy ước: đang bán = n, tạm ngừng = ~n = -n-1.
/// </summary>
public class StockLevelTests
{
    // ---------------------------------------------------------------- mã hoá
    [Theory]
    [InlineData(9, 9)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void BR_CAT_01_active_stock_is_stored_as_the_quantity_itself(int quantity, int expectedRaw)
        => Assert.Equal(expectedRaw, StockLevel.Active(quantity).Raw);

    [Theory]
    [InlineData(9, -10)]
    [InlineData(0, -1)]
    [InlineData(1, -2)]
    public void BR_CAT_01_paused_stock_is_stored_as_bitwise_not_of_quantity(int quantity, int expectedRaw)
        => Assert.Equal(expectedRaw, StockLevel.Paused(quantity).Raw);

    [Fact]
    public void BR_CAT_01_negative_quantity_is_rejected()
    {
        DomainAssert.Throws("stock.negative", () => StockLevel.Active(-1));
        DomainAssert.Throws("stock.negative", () => StockLevel.Paused(-1));
    }

    // ---------------------------------------------------------------- giải mã
    [Theory]
    [InlineData(9, true, 9)]
    [InlineData(0, true, 0)]
    [InlineData(-1, false, 0)]
    [InlineData(-10, false, 9)]
    [InlineData(-4, false, 3)]
    public void BR_CAT_01_raw_value_decodes_to_status_and_quantity(int raw, bool expectedActive, int expectedQuantity)
    {
        var s = StockLevel.FromRaw(raw);
        Assert.Equal(expectedActive, s.IsActive);
        Assert.Equal(expectedQuantity, s.Quantity);
    }

    // ---------------------------------------------------------------- tạm ngừng / mở lại
    [Fact]
    public void BR_CAT_01_pause_keeps_the_quantity()
        => Assert.Equal(-10, StockLevel.FromRaw(9).Pause().Raw);

    [Fact]
    public void BR_CAT_01_pause_twice_changes_nothing()
        => Assert.Equal(-10, StockLevel.FromRaw(-10).Pause().Raw);

    [Fact]
    public void BR_CAT_01_resume_keeps_the_quantity()
        => Assert.Equal(9, StockLevel.FromRaw(-10).Resume().Raw);

    [Fact]
    public void BR_CAT_01_resume_twice_changes_nothing()
        => Assert.Equal(9, StockLevel.FromRaw(9).Resume().Raw);

    [Fact]
    public void BR_CAT_01_pause_then_resume_is_identity_for_every_quantity_0_to_200()
    {
        for (var q = 0; q <= 200; q++)
        {
            var original = StockLevel.FromRaw(q);
            Assert.Equal(original, original.Pause().Resume());
            Assert.Equal(StockLevel.FromRaw(-q - 1), original.Pause());
        }
    }

    // ---------------------------------------------------------------- nhập hàng / hoàn kho
    [Fact]
    public void BR_CAT_01_restock_active_adds_to_raw()
        => Assert.Equal(12, StockLevel.FromRaw(9).Restock(3).Raw);

    [Fact]
    public void BR_CAT_01_restock_paused_makes_raw_more_negative_and_stays_paused()
    {
        // tạm ngừng còn 9 (-10) + 3 = tạm ngừng còn 12 = ~12 = -13
        var s = StockLevel.FromRaw(-10).Restock(3);
        Assert.Equal(-13, s.Raw);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void BR_CAT_01_restock_requires_positive_amount(int n)
        => DomainAssert.Throws("stock.invalid_amount", () => StockLevel.FromRaw(5).Restock(n));

    // ---------------------------------------------------------------- bán (trừ kho)
    [Fact]
    public void BR_CAT_01_reserve_subtracts_quantity()
        => Assert.Equal(3, StockLevel.FromRaw(5).Reserve(2).Raw);

    [Fact]
    public void BR_CAT_01_reserve_exactly_all_items_leaves_zero_and_still_active()
        => Assert.Equal(0, StockLevel.FromRaw(2).Reserve(2).Raw);

    [Fact]
    public void BR_CAT_01_cannot_reserve_more_than_available()
        => DomainAssert.Throws("stock.insufficient", () => StockLevel.FromRaw(1).Reserve(2));

    [Fact]
    public void BR_CAT_01_cannot_reserve_from_paused_listing_even_if_it_has_items()
        => DomainAssert.Throws("stock.not_active", () => StockLevel.FromRaw(-6).Reserve(1));

    [Fact]
    public void BR_CAT_01_reserve_requires_positive_amount()
        => DomainAssert.Throws("stock.invalid_amount", () => StockLevel.FromRaw(5).Reserve(0));
}
