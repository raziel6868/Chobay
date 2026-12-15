using Chobay.Domain.Common;

namespace Chobay.Domain.Orders;

/// <summary>
/// Một đơn hàng = một người mua + MỘT người bán (giỏ nhiều seller được tách thành nhiều đơn khi checkout).
/// Tiền và địa chỉ được CHỤP (snapshot) tại thời điểm đặt: seller đổi giá sau đó không ảnh hưởng đơn cũ.
/// </summary>
public class Order
{
    public int Id { get; set; }
    public int BuyerId { get; set; }
    public int SellerId { get; set; }
    public OrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal Total { get; set; }
    public string ShippingAddress { get; set; } = "";
    public string? Carrier { get; set; }
    public string? TrackingNumber { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public DateTime? ShippedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public List<OrderItem> Items { get; set; } = [];

    // ------------------------------------------------------------------ Người 2

    /// <summary>
    /// Tạo đơn từ một OrderDraft (kết quả CheckoutCalculator.Split). Quy tắc:
    ///   - addressSnapshot rỗng/khoảng trắng → DomainException "order.address_required"
    /// Kết quả: Status = PendingPayment, CreatedAtUtc = nowUtc, Subtotal/ShippingFee/Total và Items
    /// (ListingId, TitleSnapshot, UnitPrice, Quantity) chép NGUYÊN từ draft.
    /// </summary>
    public static Order CreateFromDraft(int buyerId, OrderDraft draft, string addressSnapshot, DateTime nowUtc)
        => throw new NotImplementedException("BR-CHK-02: Người 2 implement");

    /// <summary>PendingPayment → Paid (Actor.System), ghi PaidAtUtc.</summary>
    public void MarkPaid(DateTime nowUtc)
        => throw new NotImplementedException("BR-PAY-01: Người 2 implement");

    /// <summary>
    /// Huỷ đơn theo bảng chuyển trạng thái. reason rỗng → "order.reason_required".
    /// Ghi CancelReason, CancelledAtUtc. (Việc hoàn kho do service gọi StockLevel.Restock cho từng Item.)
    /// </summary>
    public void Cancel(Actor actor, string reason, DateTime nowUtc)
        => throw new NotImplementedException("BR-ORD-02: Người 2 implement");

    // ------------------------------------------------------------------ Người 3

    /// <summary>Paid → Shipped (Actor.Seller). carrier hoặc trackingNumber rỗng → "order.tracking_required".</summary>
    public void MarkShipped(string carrier, string trackingNumber, DateTime nowUtc)
        => throw new NotImplementedException("BR-ORD-03: Người 3 implement");

    /// <summary>Shipped → Delivered (Buyer hoặc System), ghi DeliveredAtUtc.</summary>
    public void ConfirmDelivered(Actor actor, DateTime nowUtc)
        => throw new NotImplementedException("BR-ORD-03: Người 3 implement");

    /// <summary>Delivered → Completed (Buyer hoặc System), ghi CompletedAtUtc.</summary>
    public void Complete(Actor actor, DateTime nowUtc)
        => throw new NotImplementedException("BR-ORD-03: Người 3 implement");
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ListingId { get; set; }
    public string TitleSnapshot { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Giỏ hàng lưu trên server: mỗi (BuyerId, ListingId) chỉ có một dòng.</summary>
public class CartItem
{
    public int Id { get; set; }
    public int BuyerId { get; set; }
    public int ListingId { get; set; }
    public int Quantity { get; set; }
    public DateTime AddedAtUtc { get; set; }
}
