using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

// Tách dữ liệu giá theo thời điểm khỏi bảng sản phẩm.
// ListingPrice là thực thể yếu: không có Id riêng, khoá chính = (ListingId, EffectiveFromUtc).
// Đổi giá = INSERT dòng mới, không sửa dòng cũ để lưu toàn bộ lịch sử giá.

public class ListingPrice
{
    public int ListingId { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public decimal Price { get; set; }
}

public static class PriceSchedule
{
    /// <summary>Mức giảm tối thiểu (5%) để hiển thị badge giảm giá và giá gạch ngang.</summary>
    public const decimal MinBadgeDiscountRate = 0.05m;

    /// <summary>Cửa sổ tham chiếu chống nâng giá ảo (kiểu EU Omnibus 30 ngày).</summary>
    public static readonly TimeSpan ReferencePriceWindow = TimeSpan.FromDays(30);

    /// <summary>Số lịch hẹn giá tương lai tối đa trên mỗi tin đăng.</summary>
    public const int MaxScheduledPrices = 5;

    /// <summary>Chân trời thời gian tối đa được phép hẹn giờ đổi giá.</summary>
    public static readonly TimeSpan MaxScheduleHorizon = TimeSpan.FromDays(90);

    /// <summary>
    /// Giá đang áp dụng tại thời điểm <paramref name="atUtc"/> = dòng có EffectiveFromUtc &lt;= atUtc LỚN NHẤT.
    /// Không có dòng nào thoả → null (chưa có giá). Thứ tự của danh sách đầu vào là tuỳ ý.
    /// </summary>
    public static decimal? CurrentPrice(IEnumerable<ListingPrice> prices, DateTime atUtc)
        => prices
            .Where(p => p.EffectiveFromUtc <= atUtc)
            .OrderByDescending(p => p.EffectiveFromUtc)
            .Select(p => (decimal?)p.Price)
            .FirstOrDefault();

    /// <summary>
    /// Giá liền trước giá đang áp dụng (để hiển thị "Giá trước đó"). Không có → null.
    /// Giá hẹn giờ trong tương lai KHÔNG được tính.
    /// </summary>
    public static decimal? PreviousPrice(IEnumerable<ListingPrice> prices, DateTime atUtc)
        => prices
            .Where(p => p.EffectiveFromUtc <= atUtc)
            .OrderByDescending(p => p.EffectiveFromUtc)
            .Skip(1)
            .Select(p => (decimal?)p.Price)
            .FirstOrDefault();

    /// <summary>
    /// Giá tham chiếu hợp lệ để hiển thị gạch ngang chống "giảm giá ảo" (rút gọn từ EU Omnibus 30 ngày):
    ///   - Lấy giá THẤP NHẤT từng áp dụng trong 30 ngày trước thời điểm hiệu lực của giá hiện tại
    ///     (bao gồm giá đang nối tiếp từ trước mốc -30 ngày bước vào cửa sổ).
    ///   - Chỉ trả về giá tham chiếu đó nếu giá hiện tại thực sự thấp hơn tối thiểu 5% (MinBadgeDiscountRate).
    /// </summary>
    public static decimal? DiscountReferencePrice(IEnumerable<ListingPrice> prices, DateTime atUtc)
    {
        var effective = prices
            .Where(p => p.EffectiveFromUtc <= atUtc)
            .OrderByDescending(p => p.EffectiveFromUtc)
            .ToList();

        if (effective.Count < 2)
            return null;

        var current = effective[0];
        // Chống Perpetual Sale (FTC/EU): sau 30 ngày giữ nguyên mức giảm thì coi như giá thường mới, tự tắt gạch ngang.
        if (atUtc - current.EffectiveFromUtc > ReferencePriceWindow)
            return null;

        var windowStart = current.EffectiveFromUtc - ReferencePriceWindow;
        var prior = effective.Skip(1).ToList();

        var activeInWindow = prior.Where(p => p.EffectiveFromUtc >= windowStart).ToList();
        var carryIn = prior.FirstOrDefault(p => p.EffectiveFromUtc < windowStart);
        if (carryIn is not null)
            activeInWindow.Add(carryIn);

        if (activeInWindow.Count == 0)
            return null;

        var lowestPrior30d = activeInWindow.Min(p => p.Price);
        if (lowestPrior30d <= 0 || current.Price >= lowestPrior30d)
            return null;

        var discountRate = (lowestPrior30d - current.Price) / lowestPrior30d;
        return discountRate >= MinBadgeDiscountRate ? lowestPrior30d : null;
    }

    /// <summary>Phần trăm giảm thực tế (làm tròn AwayFromZero), chỉ trả số khi >= 5%; ngược lại null.</summary>
    public static int? DiscountPercent(decimal currentPrice, decimal? discountReferencePrice)
    {
        if (discountReferencePrice is null || discountReferencePrice <= 0 || currentPrice >= discountReferencePrice)
            return null;

        var rate = (discountReferencePrice.Value - currentPrice) / discountReferencePrice.Value;
        if (rate < MinBadgeDiscountRate)
            return null;

        return Math.Min(99, (int)Math.Round(rate * 100m, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// Giá hợp lệ khi &gt; 0 và có tối đa 2 chữ số thập phân.
    /// Vi phạm → DomainException "price.invalid".
    /// </summary>
    public static void EnsureValidPrice(decimal price)
    {
        if (price <= 0 || decimal.Round(price, 2) != price)
            throw new DomainException("price.invalid", "Giá phải lớn hơn 0 và có tối đa 2 chữ số thập phân");
    }
}
