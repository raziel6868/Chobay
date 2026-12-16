using Chobay.Domain.Common;

namespace Chobay.Domain.Orders;

// ============================================================================
// LÁT 2 – NGƯỜI 2 (Người mua: Giỏ → Đơn → Thanh toán)
// ============================================================================

/// <summary>Một dòng trong giỏ, đã kèm giá HIỆN TẠI của tin (lấy từ ListingPrice lúc checkout).</summary>
public record CheckoutLine(int ListingId, int SellerId, string Title, decimal UnitPrice, int Quantity, decimal ShippingFee);

/// <summary>Bản nháp của MỘT đơn hàng (một seller).</summary>
public record OrderDraft(int SellerId, IReadOnlyList<CheckoutLine> Lines, decimal Subtotal, decimal ShippingFee, decimal Total);

public static class CheckoutCalculator
{
    /// <summary>
    /// Tách giỏ thành các đơn theo seller. Quy tắc:
    ///   - giỏ rỗng → DomainException "cart.empty"
    ///   - Quantity &lt; 1 → "cart.invalid_quantity"
    ///   - một ListingId xuất hiện 2 lần → "cart.duplicate_listing"
    ///   - nhóm theo SellerId, các đơn sắp theo SellerId TĂNG DẦN, các dòng trong đơn giữ thứ tự đầu vào
    ///   - Subtotal = Σ(UnitPrice × Quantity)
    ///   - ShippingFee của đơn = phí ship CAO NHẤT trong các dòng của seller đó ("combined shipping":
    ///     mua nhiều món của cùng một người bán thì gửi chung một kiện)
    ///   - Total = Subtotal + ShippingFee; mọi số tiền làm tròn 2 chữ số, MidpointRounding.AwayFromZero
    /// </summary>
    public static IReadOnlyList<OrderDraft> Split(IEnumerable<CheckoutLine> lines)
    {
        var list = lines.ToList();
        if (list.Count == 0)
            throw new DomainException("cart.empty", "Giỏ hàng trống");

        var seen = new HashSet<int>();
        foreach (var line in list)
        {
            if (line.Quantity < 1)
                throw new DomainException("cart.invalid_quantity", "Số lượng sản phẩm phải lớn hơn 0");
            if (!seen.Add(line.ListingId))
                throw new DomainException("cart.duplicate_listing", "Sản phẩm bị trùng trong giỏ hàng");
        }

        // Nhóm theo từng người bán, sắp tăng dần theo SellerId, giữ thứ tự các dòng đầu vào.
        return list
            .GroupBy(l => l.SellerId)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var groupLines = g.ToList();
                var subtotal = Math.Round(groupLines.Sum(l => l.UnitPrice * l.Quantity), 2, MidpointRounding.AwayFromZero);
                var shippingFee = Math.Round(groupLines.Max(l => l.ShippingFee), 2, MidpointRounding.AwayFromZero);
                var total = Math.Round(subtotal + shippingFee, 2, MidpointRounding.AwayFromZero);
                return new OrderDraft(g.Key, groupLines, subtotal, shippingFee, total);
            })
            .ToList();
    }
}

public static class PaymentExpiryPolicy
{
    /// <summary>Thời gian chờ thanh toán mặc định.</summary>
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Đơn quá hạn thanh toán khi: Status == PendingPayment VÀ nowUtc &gt;= CreatedAtUtc + window.
    /// Đơn ở trạng thái khác luôn trả false (đã trả tiền rồi thì không bao giờ "quá hạn").
    /// </summary>
    public static bool IsExpired(Order order, DateTime nowUtc, TimeSpan window)
        => order.Status == OrderStatus.PendingPayment && nowUtc >= order.CreatedAtUtc + window;
}

public enum PaymentMethod { MockPayPal = 0, CashOnDelivery = 1 }

public enum PaymentStatus { Succeeded = 0, Failed = 1 }

/// <summary>
/// Giao dịch thanh toán. IdempotencyKey là UNIQUE trong DB: client gửi lại cùng key (bấm 2 lần, mạng lag)
/// thì server trả lại kết quả cũ chứ không tạo giao dịch thứ hai. KHÔNG BAO GIỜ lưu số thẻ (PCI DSS).
/// </summary>
public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string ProviderTxnId { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}

public static class PaymentRules
{
    /// <summary>
    /// Kiểm tra trước khi thu tiền:
    ///   - order.Status khác PendingPayment → DomainException "payment.order_not_payable"
    ///   - amount khác order.Total (so sánh chính xác, không làm tròn) → "payment.amount_mismatch"
    /// Lý do: KHÔNG tin số tiền do client gửi lên (lỗi có thật ở một project tham khảo).
    /// </summary>
    public static void EnsurePayable(Order order, decimal amount)
    {
        if (order.Status != OrderStatus.PendingPayment)
            throw new DomainException("payment.order_not_payable", "Đơn hàng không ở trạng thái chờ thanh toán");

        if (amount != order.Total)
            throw new DomainException("payment.amount_mismatch", "Số tiền thanh toán không khớp với tổng đơn hàng");
    }
}
