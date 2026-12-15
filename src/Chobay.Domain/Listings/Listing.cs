using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

// ============================================================================
// LÁT 1 – NGƯỜI 1. Vòng đời tin đăng:
//
//   Draft ──Publish──▶ Published(đang bán) ⇄ Published(tạm ngừng) ──End──▶ Ended
//     └───────────────────────End──────────────────────────────────────────▲
//
// "Đang bán" hay "tạm ngừng" KHÔNG lưu ở Status mà nằm ở DẤU của Stock (xem StockLevel).
// Bản nháp được lưu với Stock ở trạng thái tạm ngừng.
// ============================================================================

public enum ItemCondition { New = 0, Used = 1, Refurbished = 2, ForParts = 3 }

public enum ListingStatus { Draft = 0, Published = 1, Ended = 2 }

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class ListingImage
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string Url { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Listing
{
    public int Id { get; set; }
    public int SellerId { get; set; }
    public int CategoryId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public ItemCondition Condition { get; set; }
    /// <summary>Phí ship cho tin này. Nhiều món cùng seller trong một đơn → lấy phí cao nhất (xem CheckoutCalculator).</summary>
    public decimal ShippingFee { get; set; }
    public ListingStatus Status { get; set; }
    public StockLevel Stock { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public List<ListingPrice> Prices { get; set; } = [];
    public List<ListingImage> Images { get; set; } = [];

    /// <summary>Đang hiển thị để bán và mua được: Published + Stock đang bán + còn hàng.</summary>
    public bool IsPurchasable
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>
    /// Tạo bản nháp. Quy tắc:
    ///   - seller chưa xác minh → DomainException "seller.not_verified"
    ///   - title rỗng/khoảng trắng hoặc dài hơn 120 ký tự → "listing.invalid_title"
    ///   - quantity &lt; 1 → "stock.invalid_amount";  shippingFee &lt; 0 → "listing.invalid_shipping"
    ///   - giá đầu tiên kiểm tra bằng PriceSchedule.EnsureValidPrice, hiệu lực từ nowUtc
    /// Kết quả: Status = Draft, Stock = Paused(quantity), Prices có đúng 1 dòng, CreatedAtUtc = nowUtc.
    /// </summary>
    public static Listing CreateDraft(int sellerId, bool sellerVerified, int categoryId, string title, string description,
        ItemCondition condition, decimal initialPrice, int quantity, decimal shippingFee, DateTime nowUtc)
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>Draft → Published (Stock chuyển sang đang bán). Trạng thái khác → "listing.invalid_transition".</summary>
    public void Publish()
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>Chỉ khi Published và đang bán. Khác → "listing.invalid_transition".</summary>
    public void Pause()
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>Chỉ khi Published và đang tạm ngừng. Khác → "listing.invalid_transition".</summary>
    public void Resume()
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>Draft/Published → Ended, Stock chuyển sang tạm ngừng (giữ số lượng). Đã Ended → "listing.invalid_transition".</summary>
    public void End()
        => throw new NotImplementedException("BR-CAT-01: Người 1 implement");

    /// <summary>
    /// Đổi giá = THÊM một dòng ListingPrice, không sửa dòng cũ. Quy tắc:
    ///   - tin đã Ended → "listing.invalid_transition"
    ///   - giá không hợp lệ → "price.invalid"
    ///   - effectiveFromUtc &lt; nowUtc (sửa giá quá khứ) → "price.backdated"
    ///   - đã có dòng cùng EffectiveFromUtc → "price.duplicate_time"
    /// </summary>
    public void ChangePrice(decimal newPrice, DateTime effectiveFromUtc, DateTime nowUtc)
        => throw new NotImplementedException("BR-CAT-03: Người 1 implement");

    public decimal? CurrentPrice(DateTime nowUtc) => PriceSchedule.CurrentPrice(Prices, nowUtc);
}
