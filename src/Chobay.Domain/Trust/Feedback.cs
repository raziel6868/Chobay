using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Orders;

namespace Chobay.Domain.Trust;

// ============================================================================
// LÁT 3 – NGƯỜI 3 (Sau bán hàng & Quản trị)
// ============================================================================

public enum FeedbackRating { Positive = 1, Neutral = 0, Negative = -1 }

public enum FeedbackDirection { BuyerToSeller = 0, SellerToBuyer = 1 }

/// <summary>Đánh giá sau giao dịch. UNIQUE (OrderId, Direction): mỗi chiều chỉ đánh giá một lần cho mỗi đơn.</summary>
public class Feedback
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int FromUserId { get; set; }
    public int ToUserId { get; set; }
    public FeedbackDirection Direction { get; set; }
    public FeedbackRating Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}

public record FeedbackSummary(int Positive, int Neutral, int Negative, int Score, decimal? PositivePercent);

public static class FeedbackRules
{
    /// <summary>Được để feedback trong vòng 60 ngày kể từ khi nhận hàng.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromDays(60);

    /// <summary>
    /// Kiểm tra quyền để feedback và trả về chiều đánh giá. Thứ tự kiểm tra:
    ///   1. fromUserId không phải buyer cũng không phải seller của đơn → DomainException "feedback.not_party"
    ///   2. đơn chưa Delivered/Completed → "feedback.order_not_delivered"
    ///   3. nowUtc &gt; DeliveredAtUtc + Window → "feedback.window_closed"
    ///   4. seller đánh giá buyer mà rating khác Positive → "feedback.seller_positive_only"
    ///      (quy tắc quan sát từ eBay: người bán chỉ được để đánh giá tích cực cho người mua)
    /// buyer → BuyerToSeller; seller → SellerToBuyer.
    /// </summary>
    public static FeedbackDirection Validate(Order order, int fromUserId, FeedbackRating rating, DateTime nowUtc)
    {
        // 1. Chỉ buyer hoặc seller của đơn mới được để lại đánh giá.
        FeedbackDirection direction;
        if (fromUserId == order.BuyerId)
            direction = FeedbackDirection.BuyerToSeller;
        else if (fromUserId == order.SellerId)
            direction = FeedbackDirection.SellerToBuyer;
        else
            throw new DomainException("feedback.not_party", "Bạn không phải bên liên quan của đơn hàng này");

        // 2. Đơn phải ở trạng thái đã giao hoặc hoàn tất.
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.Completed))
            throw new DomainException("feedback.order_not_delivered", "Chỉ có thể đánh giá sau khi đơn đã được giao");

        // 3. Thời hạn đánh giá là 60 ngày kể từ DeliveredAtUtc.
        if (order.DeliveredAtUtc is null || nowUtc > order.DeliveredAtUtc.Value + Window)
            throw new DomainException("feedback.window_closed", "Đã quá thời hạn 60 ngày để đánh giá đơn hàng này");

        // 4. Người bán chỉ được gửi đánh giá tích cực cho người mua.
        if (direction == FeedbackDirection.SellerToBuyer && rating != FeedbackRating.Positive)
            throw new DomainException("feedback.seller_positive_only", "Người bán chỉ được gửi đánh giá tích cực cho người mua");

        return direction;
    }
}

public static class FeedbackScore
{
    /// <summary>
    /// Điểm uy tín:
    ///   Score = số Positive − số Negative (Neutral không cộng không trừ)
    ///   PositivePercent = Positive / (Positive + Negative) × 100, làm tròn 1 chữ số (AwayFromZero);
    ///                     null khi Positive + Negative = 0 (Neutral không tính vào mẫu số)
    /// </summary>
    public static FeedbackSummary Calculate(IEnumerable<FeedbackRating> ratings)
    {
        int positive = 0, neutral = 0, negative = 0;
        foreach (var r in ratings)
        {
            switch (r)
            {
                case FeedbackRating.Positive: positive++; break;
                case FeedbackRating.Neutral:  neutral++;  break;
                case FeedbackRating.Negative: negative++; break;
            }
        }

        var score = positive - negative;
        var denominator = positive + negative;
        decimal? percent = denominator == 0
            ? null
            : Math.Round((decimal)positive / denominator * 100m, 1, MidpointRounding.AwayFromZero);

        return new FeedbackSummary(positive, neutral, negative, score, percent);
    }
}

public static class OrderAccessPolicy
{
    /// <summary>
    /// Chống IDOR: chỉ buyer của đơn, seller của đơn, hoặc admin có quyền ViewAllOrders mới được xem.
    /// </summary>
    public static bool CanView(Order order, int userId, AdminPermission permissions)
        => order.BuyerId == userId
        || order.SellerId == userId
        || Permissions.HasAll(permissions, AdminPermission.ViewAllOrders);
}

public static class AutoCompletePolicy
{
    /// <summary>Thời hạn đổi trả mặc định sau khi nhận hàng.</summary>
    public static readonly TimeSpan DefaultReturnWindow = TimeSpan.FromDays(7);

    /// <summary>true khi Status == Delivered VÀ nowUtc &gt;= DeliveredAtUtc + returnWindow.</summary>
    public static bool ShouldAutoComplete(Order order, DateTime nowUtc, TimeSpan returnWindow)
        => order.Status == OrderStatus.Delivered
        && order.DeliveredAtUtc is not null
        && nowUtc >= order.DeliveredAtUtc.Value + returnWindow;
}
