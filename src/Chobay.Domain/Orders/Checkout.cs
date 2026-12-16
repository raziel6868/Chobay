using Chobay.Domain.Common;

namespace Chobay.Domain.Orders;

// Quy trình giỏ hàng, tách đơn theo người bán và xử lý thanh toán.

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

/// <summary>Phương thức thanh toán. Hiện hành trên hệ thống là VietQr; giá trị ChobayPay = 0 chỉ giữ lại để tương thích ngược cho API test cũ.</summary>
public enum PaymentMethod { ChobayPay = 0, CashOnDelivery = 1, VietQr = 2 }

public static class VietQrTransferRules
{
    public const int MaxBankTransactionLength = 80;

    /// <summary>
    /// Nội dung chuyển khoản NAPAS 247 ngắn gọn, ASCII không dấu (&lt;= 25 ký tự) để app ngân hàng không cắt chuỗi khi đối soát.
    /// </summary>
    public static string BuildTransferContent(int orderId) => $"CHOBAY DH{orderId}";

    /// <summary>
    /// Chuẩn hoá mã giao dịch ngân hàng do kế toán/Admin nhập khi đối soát. Rỗng hoặc &gt; 80 ký tự → "payment.bank_ref_required".
    /// </summary>
    public static string NormalizeBankTransactionId(string? bankTransactionId)
    {
        var clean = (bankTransactionId ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(clean) || clean.Length > MaxBankTransactionLength)
            throw new DomainException("payment.bank_ref_required", "Vui lòng nhập mã giao dịch ngân hàng hợp lệ (1–80 ký tự)");
        return clean;
    }

    public static string BuildIdempotencyKey(string normalizedBankTxnId) => $"vietqr:{normalizedBankTxnId}";
}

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
    /// Lý do: không tin số tiền do client gửi lên, luôn đối chiếu với tổng đơn ở server.
    /// </summary>
    public static void EnsurePayable(Order order, decimal amount)
    {
        if (order.Status != OrderStatus.PendingPayment)
            throw new DomainException("payment.order_not_payable", "Đơn hàng không ở trạng thái chờ thanh toán");

        if (amount != order.Total)
            throw new DomainException("payment.amount_mismatch", "Số tiền thanh toán không khớp với tổng đơn hàng");
    }
}
