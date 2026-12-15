using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using static Chobay.Domain.Trust.FeedbackRating;

namespace Chobay.Tests.Slice3_PostSale;

/// <summary>BR-TRU-01 – Feedback sau giao dịch và điểm uy tín.</summary>
public class FeedbackTests
{
    private const int BuyerId = 42, SellerId = 7, StrangerId = 99;
    private static readonly DateTime DeliveredAt = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Dec10 = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    private static Order WithStatus(OrderStatus s) => new()
    {
        Id = 1, BuyerId = BuyerId, SellerId = SellerId, Status = s,
        DeliveredAtUtc = s is OrderStatus.Delivered or OrderStatus.Completed ? DeliveredAt : null,
    };

    // ---------------------------------------------------------------- quyền để feedback
    [Theory]
    [InlineData(Positive)]
    [InlineData(Neutral)]
    [InlineData(Negative)]
    public void BR_TRU_01_buyer_can_leave_any_rating(FeedbackRating rating)
        => Assert.Equal(FeedbackDirection.BuyerToSeller, FeedbackRules.Validate(WithStatus(OrderStatus.Delivered), BuyerId, rating, Dec10));

    [Fact]
    public void BR_TRU_01_seller_can_leave_positive_for_buyer()
        => Assert.Equal(FeedbackDirection.SellerToBuyer, FeedbackRules.Validate(WithStatus(OrderStatus.Completed), SellerId, Positive, Dec10));

    [Theory]
    [InlineData(Neutral)]
    [InlineData(Negative)]
    public void BR_TRU_01_seller_can_only_leave_positive(FeedbackRating rating)
        => DomainAssert.Throws("feedback.seller_positive_only", () => FeedbackRules.Validate(WithStatus(OrderStatus.Delivered), SellerId, rating, Dec10));

    [Fact]
    public void BR_TRU_01_stranger_cannot_leave_feedback()
        => DomainAssert.Throws("feedback.not_party", () => FeedbackRules.Validate(WithStatus(OrderStatus.Delivered), StrangerId, Positive, Dec10));

    [Theory]
    [InlineData(OrderStatus.PendingPayment)]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Shipped)]
    [InlineData(OrderStatus.Cancelled)]
    public void BR_TRU_01_feedback_only_after_delivery(OrderStatus status)
        => DomainAssert.Throws("feedback.order_not_delivered", () => FeedbackRules.Validate(WithStatus(status), BuyerId, Positive, Dec10));

    [Fact]
    public void BR_TRU_01_window_is_60_days_inclusive()
    {
        var order = WithStatus(OrderStatus.Completed);
        Assert.Equal(FeedbackDirection.BuyerToSeller, FeedbackRules.Validate(order, BuyerId, Positive, DeliveredAt.AddDays(60)));
        DomainAssert.Throws("feedback.window_closed", () => FeedbackRules.Validate(order, BuyerId, Positive, DeliveredAt.AddDays(60).AddSeconds(1)));
    }

    [Fact]
    public void BR_TRU_01_checks_run_in_documented_order()
    {
        // người lạ + đơn chưa giao → lỗi "not_party" (kiểm tra 1 đứng trước kiểm tra 2)
        DomainAssert.Throws("feedback.not_party", () => FeedbackRules.Validate(WithStatus(OrderStatus.Shipped), StrangerId, Negative, Dec10));
        // seller Negative + đơn chưa giao → lỗi "order_not_delivered" (kiểm tra 2 đứng trước kiểm tra 4)
        DomainAssert.Throws("feedback.order_not_delivered", () => FeedbackRules.Validate(WithStatus(OrderStatus.Shipped), SellerId, Negative, Dec10));
    }

    // ---------------------------------------------------------------- điểm uy tín
    [Fact]
    public void BR_TRU_01_score_and_percent_example()
    {
        var s = FeedbackScore.Calculate([Positive, Positive, Positive, Neutral, Negative]);
        Assert.Equal(new FeedbackSummary(Positive: 3, Neutral: 1, Negative: 1, Score: 2, PositivePercent: 75.0m), s);
    }

    [Fact]
    public void BR_TRU_01_no_feedback_gives_null_percent()
        => Assert.Equal(new FeedbackSummary(0, 0, 0, 0, null), FeedbackScore.Calculate([]));

    [Fact]
    public void BR_TRU_01_neutral_only_gives_null_percent_because_neutral_is_not_in_denominator()
        => Assert.Equal(new FeedbackSummary(0, 2, 0, 0, null), FeedbackScore.Calculate([Neutral, Neutral]));

    [Fact]
    public void BR_TRU_01_only_negative_gives_zero_percent_and_negative_score()
        => Assert.Equal(new FeedbackSummary(0, 0, 1, -1, 0.0m), FeedbackScore.Calculate([Negative]));

    [Theory]
    [InlineData(2, 1, "66.7")]  // 66.666…
    [InlineData(1, 2, "33.3")]  // 33.333…
    [InlineData(41, 39, "51.3")] // 51.25 → 51.3 (AwayFromZero; làm tròn kiểu ngân hàng sẽ ra 51.2)
    public void BR_TRU_01_percent_rounds_to_one_decimal_away_from_zero(int pos, int neg, string expected)
    {
        var ratings = Enumerable.Repeat(Positive, pos).Concat(Enumerable.Repeat(Negative, neg));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), FeedbackScore.Calculate(ratings).PositivePercent);
    }
}
