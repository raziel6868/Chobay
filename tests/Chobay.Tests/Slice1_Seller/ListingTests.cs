using Chobay.Domain.Listings;

namespace Chobay.Tests.Slice1_Seller;

/// <summary>BR-CAT-01 / BR-CAT-03 – Vòng đời tin đăng và đổi giá.</summary>
public class ListingTests
{
    private static readonly DateTime Now = TestTime.Now;

    private static Listing NewDraft(int quantity = 5, decimal price = 100_000m)
        => Listing.CreateDraft(sellerId: 7, sellerVerified: true, categoryId: 3, title: "Clean Code", description: "Sách cũ",
            condition: ItemCondition.Used, initialPrice: price, quantity: quantity, shippingFee: 20_000m, nowUtc: Now);

    private static Listing Published(int raw) => new() { Status = ListingStatus.Published, Stock = StockLevel.FromRaw(raw) };

    // ---------------------------------------------------------------- tạo bản nháp
    [Fact]
    public void BR_CAT_01_unverified_seller_cannot_create_listing()
        => DomainAssert.Throws("seller.not_verified", () => Listing.CreateDraft(7, false, 3, "Clean Code", "", ItemCondition.Used, 100_000m, 5, 20_000m, Now));

    [Fact]
    public void BR_CAT_01_new_draft_is_not_on_sale_and_has_exactly_one_price()
    {
        var l = NewDraft(quantity: 5);

        Assert.Equal(ListingStatus.Draft, l.Status);
        Assert.Equal(-6, l.Stock.Raw);                // bản nháp = tạm ngừng còn 5 = ~5
        Assert.Equal(7, l.SellerId);
        Assert.Equal(3, l.CategoryId);
        Assert.Equal("Clean Code", l.Title);
        Assert.Equal(ItemCondition.Used, l.Condition);
        Assert.Equal(20_000m, l.ShippingFee);
        Assert.Equal(Now, l.CreatedAtUtc);
        var price = Assert.Single(l.Prices);
        Assert.Equal(100_000m, price.Price);
        Assert.Equal(Now, price.EffectiveFromUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BR_CAT_01_blank_title_is_rejected(string title)
        => DomainAssert.Throws("listing.invalid_title", () => Listing.CreateDraft(7, true, 3, title, "", ItemCondition.New, 10m, 1, 0m, Now));

    [Fact]
    public void BR_CAT_01_title_longer_than_120_characters_is_rejected_but_120_is_ok()
    {
        DomainAssert.Throws("listing.invalid_title", () => Listing.CreateDraft(7, true, 3, new string('a', 121), "", ItemCondition.New, 10m, 1, 0m, Now));
        Assert.Equal(120, Listing.CreateDraft(7, true, 3, new string('a', 120), "", ItemCondition.New, 10m, 1, 0m, Now).Title.Length);
    }

    [Fact]
    public void BR_CAT_01_quantity_must_be_at_least_one()
        => DomainAssert.Throws("stock.invalid_amount", () => NewDraft(quantity: 0));

    [Fact]
    public void BR_CAT_01_shipping_fee_cannot_be_negative()
        => DomainAssert.Throws("listing.invalid_shipping", () => Listing.CreateDraft(7, true, 3, "A", "", ItemCondition.New, 10m, 1, -1m, Now));

    [Theory]
    [InlineData("0")]
    [InlineData("10.005")]
    public void BR_CAT_01_initial_price_must_be_valid(string price)
        => DomainAssert.Throws("price.invalid", () => NewDraft(price: decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));

    // ---------------------------------------------------------------- vòng đời
    [Fact]
    public void BR_CAT_01_publish_turns_draft_into_active_listing_with_same_quantity()
    {
        var l = NewDraft(quantity: 5);
        l.Publish();
        Assert.Equal(ListingStatus.Published, l.Status);
        Assert.Equal(5, l.Stock.Raw);
    }

    [Fact]
    public void BR_CAT_01_cannot_publish_twice()
    {
        var l = NewDraft();
        l.Publish();
        DomainAssert.Throws("listing.invalid_transition", l.Publish);
    }

    [Fact]
    public void BR_CAT_01_pause_and_resume_flip_only_the_sign()
    {
        var l = NewDraft(quantity: 5);
        l.Publish();
        l.Pause();
        Assert.Equal(-6, l.Stock.Raw);
        Assert.Equal(ListingStatus.Published, l.Status);
        l.Resume();
        Assert.Equal(5, l.Stock.Raw);
    }

    [Fact]
    public void BR_CAT_01_invalid_pause_and_resume_are_rejected()
    {
        var draft = NewDraft();
        DomainAssert.Throws("listing.invalid_transition", draft.Pause);   // bản nháp chưa đăng
        DomainAssert.Throws("listing.invalid_transition", draft.Resume);

        var active = Published(5);
        DomainAssert.Throws("listing.invalid_transition", active.Resume); // đang bán rồi

        var paused = Published(-6);
        DomainAssert.Throws("listing.invalid_transition", paused.Pause);  // đang tạm ngừng rồi
    }

    [Fact]
    public void BR_CAT_01_end_stops_selling_but_keeps_quantity()
    {
        var l = Published(5);
        l.End();
        Assert.Equal(ListingStatus.Ended, l.Status);
        Assert.Equal(-6, l.Stock.Raw);
        DomainAssert.Throws("listing.invalid_transition", l.End);
    }

    [Fact]
    public void BR_CAT_01_draft_can_be_ended_directly()
    {
        var l = NewDraft(quantity: 2);
        l.End();
        Assert.Equal(ListingStatus.Ended, l.Status);
        Assert.Equal(-3, l.Stock.Raw);
    }

    [Theory]
    [InlineData(ListingStatus.Published, 5, true)]
    [InlineData(ListingStatus.Published, 0, false)]  // đang bán nhưng hết hàng
    [InlineData(ListingStatus.Published, -6, false)] // tạm ngừng
    [InlineData(ListingStatus.Draft, 5, false)]
    [InlineData(ListingStatus.Ended, 5, false)]
    public void BR_CAT_01_purchasable_only_when_published_active_and_in_stock(ListingStatus status, int raw, bool expected)
        => Assert.Equal(expected, new Listing { Status = status, Stock = StockLevel.FromRaw(raw) }.IsPurchasable);

    // ---------------------------------------------------------------- đổi giá (thực thể yếu)
    [Fact]
    public void BR_CAT_03_change_price_inserts_a_new_row_and_never_edits_the_old_one()
    {
        var l = NewDraft(price: 100_000m);
        var original = l.Prices[0];

        l.ChangePrice(90_000m, Now.AddHours(1), Now);

        Assert.Equal(2, l.Prices.Count);
        Assert.Same(original, l.Prices[0]);
        Assert.Equal(100_000m, original.Price);
        Assert.Equal(Now, original.EffectiveFromUtc);
        Assert.Contains(l.Prices, p => p.Price == 90_000m && p.EffectiveFromUtc == Now.AddHours(1));
    }

    [Fact]
    public void BR_CAT_03_scheduled_price_takes_effect_only_at_its_time()
    {
        var l = NewDraft(price: 100_000m);
        l.ChangePrice(90_000m, Now.AddDays(3), Now);

        Assert.Equal(100_000m, l.CurrentPrice(Now.AddDays(3).AddSeconds(-1)));
        Assert.Equal(90_000m, l.CurrentPrice(Now.AddDays(3)));
    }

    [Fact]
    public void BR_CAT_03_cannot_backdate_a_price()
        => DomainAssert.Throws("price.backdated", () => NewDraft().ChangePrice(90_000m, Now.AddMinutes(-1), Now));

    [Fact]
    public void BR_CAT_03_cannot_have_two_prices_at_the_same_moment()
        => DomainAssert.Throws("price.duplicate_time", () => NewDraft().ChangePrice(90_000m, Now, Now));

    [Fact]
    public void BR_CAT_03_invalid_new_price_is_rejected()
        => DomainAssert.Throws("price.invalid", () => NewDraft().ChangePrice(0m, Now.AddHours(1), Now));

    [Fact]
    public void BR_CAT_03_ended_listing_price_cannot_change()
    {
        var l = NewDraft();
        l.End();
        DomainAssert.Throws("listing.invalid_transition", () => l.ChangePrice(90_000m, Now.AddHours(1), Now));
    }
}
