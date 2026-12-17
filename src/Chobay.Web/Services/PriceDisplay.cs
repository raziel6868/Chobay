namespace Chobay.Web.Services;

/// <summary>
/// Chuẩn hiển thị giá VND và tỷ lệ giảm giá thống nhất cho toàn bộ giao diện Chobay.Web.
/// </summary>
public static class PriceDisplay
{
    public const decimal MinVndPrice = 1_000m;
    public const decimal MaxVndPrice = 500_000_000m;
    public const decimal MinBadgeDiscountRate = 0.05m;

    /// <summary>Chỉ hiện badge -X% khi giảm thực tế >= 5% so với giá tham chiếu 30 ngày.</summary>
    public static int? DiscountPercent(decimal? currentPrice, decimal? discountReferencePrice)
    {
        if (currentPrice is null || discountReferencePrice is null || discountReferencePrice <= 0 || currentPrice >= discountReferencePrice)
            return null;

        var rate = (discountReferencePrice.Value - currentPrice.Value) / discountReferencePrice.Value;
        if (rate < MinBadgeDiscountRate)
            return null;

        return Math.Min(99, (int)Math.Round(rate * 100m, MidpointRounding.AwayFromZero));
    }

    public static string? ValidateSellerVndPrice(decimal price)
    {
        if (price < MinVndPrice || price > MaxVndPrice)
            return $"Giá sản phẩm phải từ {MinVndPrice:N0} đ đến {MaxVndPrice:N0} đ để hỗ trợ chuyển khoản VietQR.";
        if (decimal.Truncate(price) != price)
            return "Giá VND phải là số nguyên (không nhập số lẻ thập phân).";
        return null;
    }
}
