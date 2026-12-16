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

    // ------------------------------------------------------------------ Khởi tạo & thanh toán

    /// <summary>
    /// Tạo đơn từ một OrderDraft (kết quả CheckoutCalculator.Split). Quy tắc:
    ///   - addressSnapshot rỗng/khoảng trắng → DomainException "order.address_required"
    /// Kết quả: Status = PendingPayment, CreatedAtUtc = nowUtc, Subtotal/ShippingFee/Total và Items
    /// (ListingId, TitleSnapshot, UnitPrice, Quantity) chép NGUYÊN từ draft.
    /// </summary>
    public static Order CreateFromDraft(int buyerId, OrderDraft draft, string addressSnapshot, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(addressSnapshot))
            throw new DomainException("order.address_required", "Vui lòng chọn địa chỉ giao hàng");

        return new Order
        {
            BuyerId = buyerId,
            SellerId = draft.SellerId,
            Status = OrderStatus.PendingPayment,
            Subtotal = draft.Subtotal,
            ShippingFee = draft.ShippingFee,
            Total = draft.Total,
            ShippingAddress = addressSnapshot.Trim(),
            CreatedAtUtc = nowUtc,
            Items = draft.Lines.Select(l => new OrderItem
            {
                ListingId = l.ListingId,
                TitleSnapshot = l.Title,
                UnitPrice = l.UnitPrice,
                Quantity = l.Quantity,
            }).ToList(),
        };
    }

    /// <summary>PendingPayment → Paid (Actor.System), ghi PaidAtUtc.</summary>
    public void MarkPaid(DateTime nowUtc)
    {
        OrderStateMachine.EnsureCanTransition(Status, OrderStatus.Paid, Actor.System);
        Status = OrderStatus.Paid;
        PaidAtUtc = nowUtc;
    }

    /// <summary>
    /// Huỷ đơn theo bảng chuyển trạng thái. reason rỗng → "order.reason_required".
    /// Ghi CancelReason, CancelledAtUtc. (Việc hoàn kho do service gọi StockLevel.Restock cho từng Item.)
    /// </summary>
    public void Cancel(Actor actor, string reason, DateTime nowUtc)
    {
        OrderStateMachine.EnsureCanTransition(Status, OrderStatus.Cancelled, actor);
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("order.reason_required", "Vui lòng nhập lý do huỷ đơn");

        Status = OrderStatus.Cancelled;
        CancelReason = reason.Trim();
        CancelledAtUtc = nowUtc;
    }

    // ------------------------------------------------------------------ Giao hàng & hoàn tất

    /// <summary>Paid → Shipped (Actor.Seller). carrier hoặc trackingNumber rỗng → "order.tracking_required".</summary>
    public void MarkShipped(string carrier, string trackingNumber, DateTime nowUtc)
    {
        OrderStateMachine.EnsureCanTransition(Status, OrderStatus.Shipped, Actor.Seller);
        if (string.IsNullOrWhiteSpace(carrier) || string.IsNullOrWhiteSpace(trackingNumber))
            throw new DomainException("order.tracking_required", "Vui lòng nhập đơn vị vận chuyển và mã vận đơn");

        Status = OrderStatus.Shipped;
        Carrier = carrier.Trim();
        TrackingNumber = trackingNumber.Trim();
        ShippedAtUtc = nowUtc;
    }

    /// <summary>Shipped → Delivered (Buyer hoặc System), ghi DeliveredAtUtc.</summary>
    public void ConfirmDelivered(Actor actor, DateTime nowUtc)
    {
        OrderStateMachine.EnsureCanTransition(Status, OrderStatus.Delivered, actor);
        Status = OrderStatus.Delivered;
        DeliveredAtUtc = nowUtc;
    }

    /// <summary>Delivered → Completed (Buyer hoặc System), ghi CompletedAtUtc.</summary>
    public void Complete(Actor actor, DateTime nowUtc)
    {
        OrderStateMachine.EnsureCanTransition(Status, OrderStatus.Completed, actor);
        Status = OrderStatus.Completed;
        CompletedAtUtc = nowUtc;
    }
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
