using Chobay.Domain.Listings;

namespace Chobay.Tests.Slice1_Seller;

/// <summary>BR-CAT-03 – Giá là dữ liệu phụ thuộc thời gian, lưu trong bảng ListingPrice (thực thể yếu).</summary>
public class PriceScheduleTests
{
    private static readonly DateTime Dec01 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Dec10 = new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Dec20 = new(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);

    // Cố tình đưa vào KHÔNG theo thứ tự thời gian.
    private static readonly ListingPrice[] Prices =
    [
        new() { ListingId = 1, EffectiveFromUtc = Dec20, Price = 90m },
        new() { ListingId = 1, EffectiveFromUtc = Dec01, Price = 100m },
        new() { ListingId = 1, EffectiveFromUtc = Dec10, Price = 80m },
    ];

    public static TheoryData<DateTime, decimal?> CurrentPriceCases => new()
    {
        { Dec01.AddSeconds(-1), null }, // trước giá đầu tiên → chưa có giá
        { Dec01, 100m },                // đúng thời điểm hiệu lực → áp dụng (<=)
        { Dec01.AddDays(4), 100m },
        { Dec10, 80m },
        { Dec10.AddDays(5), 80m },
        { Dec20, 90m },
        { Dec20.AddDays(30), 90m },
    };

    [Theory]
    [MemberData(nameof(CurrentPriceCases))]
    public void BR_CAT_03_current_price_is_latest_effective_price_not_after_given_time(DateTime at, decimal? expected)
        => Assert.Equal(expected, PriceSchedule.CurrentPrice(Prices, at));

    public static TheoryData<DateTime, decimal?> PreviousPriceCases => new()
    {
        { Dec01.AddDays(4), null },     // mới có một giá → không có giá trước đó
        { Dec10.AddDays(5), 100m },     // giá hẹn giờ 20/12 chưa hiệu lực nên không tính
        { Dec20.AddDays(1), 80m },
    };

    [Theory]
    [MemberData(nameof(PreviousPriceCases))]
    public void BR_CAT_03_previous_price_is_the_one_right_before_current(DateTime at, decimal? expected)
        => Assert.Equal(expected, PriceSchedule.PreviousPrice(Prices, at));

    [Fact]
    public void BR_CAT_03_no_prices_means_no_current_and_no_previous()
    {
        Assert.Null(PriceSchedule.CurrentPrice([], Dec10));
        Assert.Null(PriceSchedule.PreviousPrice([], Dec10));
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("10.5")]
    [InlineData("1000000.99")]
    public void BR_CAT_03_valid_prices_are_accepted(string price)
        => PriceSchedule.EnsureValidPrice(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.123")]
    [InlineData("0.001")]
    public void BR_CAT_03_zero_negative_or_more_than_two_decimals_is_rejected(string price)
        => DomainAssert.Throws("price.invalid",
            () => PriceSchedule.EnsureValidPrice(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));
}
