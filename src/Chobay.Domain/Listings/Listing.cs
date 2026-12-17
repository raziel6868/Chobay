using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

// ============================================================================
// Vòng đời tin đăng:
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
    public bool IsPurchasable => Status == ListingStatus.Published && Stock.IsActive && Stock.Quantity > 0;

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
    {
        if (!sellerVerified)
            throw new DomainException("seller.not_verified", "Tài khoản người bán chưa được xác minh");

        var cleanTitle = title?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(cleanTitle) || cleanTitle.Length > 120)
            throw new DomainException("listing.invalid_title", "Tiêu đề phải từ 1 đến 120 ký tự");

        if (quantity < 1)
            throw new DomainException("stock.invalid_amount", "Số lượng ban đầu phải ít nhất là 1");

        if (shippingFee < 0)
            throw new DomainException("listing.invalid_shipping", "Phí vận chuyển không được âm");

        PriceSchedule.EnsureValidPrice(initialPrice);

        return new Listing
        {
            SellerId = sellerId,
            CategoryId = categoryId,
            Title = cleanTitle,
            Description = description?.Trim() ?? "",
            Condition = condition,
            ShippingFee = shippingFee,
            Status = ListingStatus.Draft,
            Stock = StockLevel.Paused(quantity),
            CreatedAtUtc = nowUtc,
            Prices =
            [
                new ListingPrice
                {
                    EffectiveFromUtc = nowUtc,
                    Price = initialPrice,
                },
            ],
        };
    }

    /// <summary>Draft → Published (Stock chuyển sang đang bán). Trạng thái khác → "listing.invalid_transition".</summary>
    public void Publish()
    {
        if (Status != ListingStatus.Draft)
            throw new DomainException("listing.invalid_transition", "Chỉ có thể đăng bán từ bản nháp");

        Status = ListingStatus.Published;
        Stock = Stock.Resume();
    }

    /// <summary>Chỉ khi Published và đang bán. Khác → "listing.invalid_transition".</summary>
    public void Pause()
    {
        if (Status != ListingStatus.Published || !Stock.IsActive)
            throw new DomainException("listing.invalid_transition", "Chỉ có thể tạm ngừng tin đang bán");

        Stock = Stock.Pause();
    }

    /// <summary>Chỉ khi Published và đang tạm ngừng. Khác → "listing.invalid_transition".</summary>
    public void Resume()
    {
        if (Status != ListingStatus.Published || Stock.IsActive)
            throw new DomainException("listing.invalid_transition", "Chỉ có thể mở bán lại tin đang tạm ngừng");

        Stock = Stock.Resume();
    }

    /// <summary>Draft/Published → Ended, Stock chuyển sang tạm ngừng (giữ số lượng). Đã Ended → "listing.invalid_transition".</summary>
    public void End()
    {
        if (Status == ListingStatus.Ended)
            throw new DomainException("listing.invalid_transition", "Tin đăng đã kết thúc");

        Status = ListingStatus.Ended;
        Stock = Stock.Pause();
    }

    /// <summary>
    /// Đổi giá = THÊM một dòng ListingPrice, không sửa dòng cũ. Quy tắc:
    ///   - tin đã Ended → "listing.invalid_transition"
    ///   - giá không hợp lệ → "price.invalid"
    ///   - effectiveFromUtc &lt; nowUtc (sửa giá quá khứ) → "price.backdated"
    ///   - effectiveFromUtc &gt; nowUtc + 90 ngày → "price.too_far_future"
    ///   - đã có dòng cùng EffectiveFromUtc → "price.duplicate_time"
    ///   - giá mới trùng với giá liền trước tại thời điểm hiệu lực → "price.unchanged"
    ///   - vượt quá 5 lịch hẹn tương lai trên một tin → "price.too_many_scheduled"
    /// </summary>
    public void ChangePrice(decimal newPrice, DateTime effectiveFromUtc, DateTime nowUtc)
    {
        if (Status == ListingStatus.Ended)
            throw new DomainException("listing.invalid_transition", "Không thể đổi giá tin đã kết thúc");

        PriceSchedule.EnsureValidPrice(newPrice);

        if (effectiveFromUtc < nowUtc)
            throw new DomainException("price.backdated", "Không thể đặt thời điểm hiệu lực trong quá khứ");

        if (effectiveFromUtc > nowUtc + PriceSchedule.MaxScheduleHorizon)
            throw new DomainException("price.too_far_future", "Chỉ được hẹn giờ đổi giá trong vòng tối đa 90 ngày tới");

        if (Prices.Any(p => p.EffectiveFromUtc == effectiveFromUtc))
            throw new DomainException("price.duplicate_time", "Đã tồn tại mức giá tại thời điểm này");

        var priorPrice = PriceSchedule.CurrentPrice(Prices, effectiveFromUtc);
        if (priorPrice.HasValue && priorPrice.Value == newPrice)
            throw new DomainException("price.unchanged", "Giá mới phải khác mức giá liền trước tại thời điểm áp dụng");

        if (effectiveFromUtc > nowUtc && Prices.Count(p => p.EffectiveFromUtc > nowUtc) >= PriceSchedule.MaxScheduledPrices)
            throw new DomainException("price.too_many_scheduled", "Mỗi tin đăng chỉ được đặt tối đa 5 lịch hẹn giá trong tương lai");

        Prices.Add(new ListingPrice
        {
            ListingId = Id,
            EffectiveFromUtc = effectiveFromUtc,
            Price = newPrice,
        });
    }

    public decimal? CurrentPrice(DateTime nowUtc) => PriceSchedule.CurrentPrice(Prices, nowUtc);

    /// <summary>
    /// Huỷ một lịch hẹn giá trong tương lai (EffectiveFromUtc &gt; nowUtc). Không bao giờ xoá giá đã hoặc đang áp dụng.
    /// Quy tắc:
    ///   - tin đã Ended → "listing.invalid_transition"
    ///   - không tìm thấy mốc giá → "price.not_found"
    ///   - mốc giá đã hoặc đang có hiệu lực (&lt;= nowUtc) hoặc là mức giá duy nhất → "price.already_effective"
    /// </summary>
    public void CancelScheduledPrice(DateTime effectiveFromUtc, DateTime nowUtc)
    {
        if (Status == ListingStatus.Ended)
            throw new DomainException("listing.invalid_transition", "Không thể thay đổi lịch giá tin đã kết thúc");

        var target = Prices.FirstOrDefault(p => p.EffectiveFromUtc == effectiveFromUtc);
        if (target is null)
            throw new DomainException("price.not_found", "Không tìm thấy lịch hẹn giá cần huỷ");

        if (target.EffectiveFromUtc <= nowUtc || Prices.Count <= 1)
            throw new DomainException("price.already_effective", "Không thể xoá mức giá đã hoặc đang áp dụng; chỉ được huỷ lịch hẹn giá trong tương lai");

        Prices.Remove(target);
    }

    /// <summary>
    /// Xoá ảnh khỏi tin đăng. Quy tắc:
    ///   - tin đã Ended → "listing.invalid_transition"
    ///   - không tìm thấy ảnh → "image.not_found"
    ///   - tin đang Published chỉ còn 1 ảnh → "listing.image_required" (phải tải ảnh mới lên trước khi xoá ảnh cuối)
    /// </summary>
    public ListingImage RemoveImage(int imageId)
    {
        if (Status == ListingStatus.Ended)
            throw new DomainException("listing.invalid_transition", "Không thể chỉnh sửa ảnh tin đã kết thúc");

        var target = Images.FirstOrDefault(i => i.Id == imageId)
            ?? throw new DomainException("image.not_found", "Không tìm thấy ảnh sản phẩm");

        if (Status == ListingStatus.Published && Images.Count <= 1)
            throw new DomainException("listing.image_required", "Tin đang đăng bán cần giữ ít nhất 1 ảnh; hãy tải ảnh mới lên trước khi xoá");

        Images.Remove(target);
        var order = 0;
        foreach (var img in Images.OrderBy(i => i.SortOrder))
        {
            img.SortOrder = order++;
        }

        return target;
    }
}
