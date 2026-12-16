using Chobay.Domain.Common;

namespace Chobay.Domain.Orders;

// ============================================================================
// Máy trạng thái đơn hàng (dùng chung cho Người 2 và Người 3)
//
//   PendingPayment ──(System: thanh toán OK)──▶ Paid ──(Seller)──▶ Shipped ──(Buyer/System)──▶ Delivered ──(Buyer/System)──▶ Completed
//        │                                          │
//        └──(Buyer/System)──▶ Cancelled ◀──(Seller/Admin)──┘
//
// Người 2 sở hữu: PendingPayment → Paid / Cancelled, Paid → Cancelled
// Người 3 sở hữu: Paid → Shipped → Delivered → Completed
// ============================================================================

public enum OrderStatus { PendingPayment = 0, Paid = 1, Shipped = 2, Delivered = 3, Completed = 4, Cancelled = 5 }

/// <summary>Ai đang thực hiện hành động. "System" = BackgroundService / cổng thanh toán.</summary>
public enum Actor { Buyer, Seller, System, Admin }

public static class OrderStateMachine
{
    /// <summary>BẢNG CHUYỂN TRẠNG THÁI – đây chính là spec. Chỉ các cặp (from, to, actor) có trong bảng mới hợp lệ.</summary>
    public static readonly IReadOnlyList<(OrderStatus From, OrderStatus To, Actor[] AllowedActors)> Transitions =
    [
        (OrderStatus.PendingPayment, OrderStatus.Paid,      [Actor.System]),
        (OrderStatus.PendingPayment, OrderStatus.Cancelled, [Actor.Buyer, Actor.System]),
        (OrderStatus.Paid,           OrderStatus.Cancelled, [Actor.Seller, Actor.Admin]),
        (OrderStatus.Paid,           OrderStatus.Shipped,   [Actor.Seller]),
        (OrderStatus.Shipped,        OrderStatus.Delivered, [Actor.Buyer, Actor.System]),
        (OrderStatus.Delivered,      OrderStatus.Completed, [Actor.Buyer, Actor.System]),
    ];

    /// <summary>true nếu (from, to, actor) nằm trong bảng <see cref="Transitions"/>.</summary>
    public static bool CanTransition(OrderStatus from, OrderStatus to, Actor actor)
        => Transitions.Any(t => t.From == from && t.To == to && t.AllowedActors.Contains(actor));

    /// <summary>Như CanTransition nhưng ném DomainException "order.invalid_transition" khi không hợp lệ.</summary>
    public static void EnsureCanTransition(OrderStatus from, OrderStatus to, Actor actor)
    {
        if (!CanTransition(from, to, actor))
            throw new DomainException("order.invalid_transition", $"Không thể chuyển trạng thái đơn từ {from} sang {to} với vai trò {actor}");
    }
}
