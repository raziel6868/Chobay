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
        => throw new NotImplementedException("BR-TRU-01: Người 3 implement");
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
        => throw new NotImplementedException("BR-TRU-01: Người 3 implement");
}

public static class OrderAccessPolicy
{
    /// <summary>
    /// Chống IDOR: chỉ buyer của đơn, seller của đơn, hoặc admin có quyền ViewAllOrders mới được xem.
    /// </summary>
    public static bool CanView(Order order, int userId, AdminPermission permissions)
        => throw new NotImplementedException("BR-ORD-03: Người 3 implement");
}

public static class AutoCompletePolicy
{
    /// <summary>Thời hạn đổi trả mặc định sau khi nhận hàng.</summary>
    public static readonly TimeSpan DefaultReturnWindow = TimeSpan.FromDays(7);

    /// <summary>true khi Status == Delivered VÀ nowUtc &gt;= DeliveredAtUtc + returnWindow.</summary>
    public static bool ShouldAutoComplete(Order order, DateTime nowUtc, TimeSpan returnWindow)
        => throw new NotImplementedException("BR-ORD-03: Người 3 implement");
}
