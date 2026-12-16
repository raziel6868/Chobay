using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

// ============================================================================
// LÁT 1 – NGƯỜI 1
// Bài giảng của thầy: TÁCH dữ liệu phụ thuộc thời gian (giá) khỏi bảng sản phẩm.
// ListingPrice là THỰC THỂ YẾU: không có Id riêng, khoá chính = (ListingId, EffectiveFromUtc).
// Đổi giá = INSERT dòng mới, KHÔNG BAO GIỜ UPDATE → lịch sử giá tự nhiên được giữ.
// ============================================================================

public class ListingPrice
{
    public int ListingId { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public decimal Price { get; set; }
}

public static class PriceSchedule
{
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
    /// Giá hợp lệ khi &gt; 0 và có tối đa 2 chữ số thập phân.
    /// Vi phạm → DomainException "price.invalid".
    /// </summary>
    public static void EnsureValidPrice(decimal price)
    {
        if (price <= 0 || decimal.Round(price, 2) != price)
            throw new DomainException("price.invalid", "Giá phải lớn hơn 0 và có tối đa 2 chữ số thập phân");
    }
}
