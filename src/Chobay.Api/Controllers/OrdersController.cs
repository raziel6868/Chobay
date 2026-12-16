using System.ComponentModel.DataAnnotations;
using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Api.Infrastructure;
using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record OrderItemDto(int ListingId, string TitleSnapshot, decimal UnitPrice, int Quantity, decimal LineTotal);

public record OrderSummaryDto(
    int Id,
    int BuyerId,
    string BuyerName,
    int SellerId,
    string SellerName,
    OrderStatus Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    string? Carrier,
    string? TrackingNumber,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    List<OrderItemDto> Items);

public record FeedbackDto(
    int Id,
    int FromUserId,
    int ToUserId,
    FeedbackDirection Direction,
    FeedbackRating Rating,
    string Comment,
    DateTime CreatedAtUtc);

public record PaymentDto(int PaymentId, string ProviderTxnId, PaymentMethod Method, decimal Amount, DateTime CreatedAtUtc);

public record OrderDetailDto(
    int Id,
    int BuyerId,
    string BuyerName,
    int SellerId,
    string SellerName,
    OrderStatus Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    string ShippingAddress,
    string? Carrier,
    string? TrackingNumber,
    string? CancelReason,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    List<OrderItemDto> Items,
    PaymentDto? Payment,
    List<FeedbackDto> Feedbacks);

public record PayRequest(PaymentMethod Method);
public record PayResponse(int PaymentId, string ProviderTxnId);
public record CancelOrderRequest([Required] string Reason);
public record ShipOrderRequest([Required] string Carrier, [Required] string TrackingNumber);
public record LeaveFeedbackRequest(FeedbackRating Rating, [MaxLength(500)] string? Comment);

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController(ChobayDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetMyOrders()
    {
        var buyerId = User.GetUserId();
        var orders = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.BuyerId == buyerId)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

        return await MapSummariesAsync(orders);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetailDto>> GetById(int id)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == id);

        // Chống IDOR: không có quyền xem thì trả 404 để không lộ sự tồn tại của đơn hàng.
        if (order is null || !OrderAccessPolicy.CanView(order, User.GetUserId(), User.GetPermissions()))
            return NotFound();

        var names = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == order.BuyerId || u.Id == order.SellerId)
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        var payment = await db.Payments
            .AsNoTracking()
            .Where(p => p.OrderId == order.Id && p.Status == PaymentStatus.Succeeded)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new PaymentDto(p.Id, p.ProviderTxnId, p.Method, p.Amount, p.CreatedAtUtc))
            .FirstOrDefaultAsync();

        var feedbacks = await db.Feedbacks
            .AsNoTracking()
            .Where(f => f.OrderId == order.Id)
            .OrderBy(f => f.CreatedAtUtc)
            .Select(f => new FeedbackDto(f.Id, f.FromUserId, f.ToUserId, f.Direction, f.Rating, f.Comment, f.CreatedAtUtc))
            .ToListAsync();

        return new OrderDetailDto(
            order.Id,
            order.BuyerId,
            names.GetValueOrDefault(order.BuyerId, $"User #{order.BuyerId}"),
            order.SellerId,
            names.GetValueOrDefault(order.SellerId, $"Seller #{order.SellerId}"),
            order.Status,
            order.Subtotal,
            order.ShippingFee,
            order.Total,
            order.ShippingAddress,
            order.Carrier,
            order.TrackingNumber,
            order.CancelReason,
            order.CreatedAtUtc,
            order.PaidAtUtc,
            order.ShippedAtUtc,
            order.DeliveredAtUtc,
            order.CompletedAtUtc,
            order.CancelledAtUtc,
            order.Items.Select(i => new OrderItemDto(i.ListingId, i.TitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
            payment,
            feedbacks);
    }

    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<PayResponse>> Pay(
        int id,
        PayRequest req,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("payment.idempotency_key_required", "Thiếu header Idempotency-Key");

        var key = idempotencyKey.Trim();
        var buyerId = User.GetUserId();

        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.BuyerId == buyerId);
        if (order is null) return NotFound();

        // Idempotency: nếu đã xử lý với cùng Idempotency-Key cho đơn này → trả lại kết quả cũ.
        var existing = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.IdempotencyKey == key);
        if (existing is not null)
        {
            if (existing.OrderId != order.Id)
                throw new DomainException("payment.duplicate_key", "Idempotency-Key đã được dùng cho đơn hàng khác");
            return Ok(new PayResponse(existing.Id, existing.ProviderTxnId));
        }

        var now = clock.GetUtcNow().UtcDateTime;

        await using var tx = await db.Database.BeginTransactionAsync();

        // Server tự dùng order.Total, KHÔNG nhận số tiền từ client.
        PaymentRules.EnsurePayable(order, order.Total);
        order.MarkPaid(now);

        var payment = new Payment
        {
            OrderId = order.Id,
            Amount = order.Total,
            Method = req.Method,
            Status = PaymentStatus.Succeeded,
            IdempotencyKey = key,
            ProviderTxnId = $"MOCK-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            CreatedAtUtc = now,
        };
        db.Payments.Add(payment);

        try
        {
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new PayResponse(payment.Id, payment.ProviderTxnId));
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // Trường hợp 2 request song song gửi cùng lúc với cùng Idempotency-Key.
            await tx.RollbackAsync();
            var retryExisting = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.IdempotencyKey == key);
            if (retryExisting is not null && retryExisting.OrderId == order.Id)
                return Ok(new PayResponse(retryExisting.Id, retryExisting.ProviderTxnId));
            throw;
        }
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancelOrderRequest req)
    {
        var order = await db.Orders
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();

        var userId = User.GetUserId();
        var perms = User.GetPermissions();

        Actor actor;
        if (order.BuyerId == userId)
            actor = Actor.Buyer;
        else if (order.SellerId == userId)
            actor = Actor.Seller;
        else if (Permissions.HasAll(perms, AdminPermission.ResolveDisputes))
            actor = Actor.Admin;
        else
            return NotFound();

        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await db.Database.BeginTransactionAsync();

        order.Cancel(actor, req.Reason, now);

        // Hoàn kho nguyên tử theo quy ước lật bit (đang bán thì +q, tạm ngừng thì -q).
        foreach (var item in order.Items)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Listings
                SET Stock = CASE WHEN Stock >= 0 THEN Stock + {item.Quantity} ELSE Stock - {item.Quantity} END
                WHERE Id = {item.ListingId}");
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // ------------------------------------------------------------------ Lát 3 (Người 3)

    [HttpGet("/api/seller/orders")]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetSellerOrders([FromQuery] OrderStatus? status)
    {
        var sellerId = User.GetUserId();
        var query = db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.SellerId == sellerId);

        if (status is not null)
            query = query.Where(o => o.Status == status.Value);

        var orders = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

        return await MapSummariesAsync(orders);
    }

    [HttpPost("{id:int}/ship")]
    public async Task<IActionResult> Ship(int id, ShipOrderRequest req)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.SellerId == User.GetUserId());
        if (order is null) return NotFound();

        order.MarkShipped(req.Carrier, req.TrackingNumber, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/confirm-delivery")]
    public async Task<IActionResult> ConfirmDelivery(int id)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.BuyerId == User.GetUserId());
        if (order is null) return NotFound();

        order.ConfirmDelivered(Actor.Buyer, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.BuyerId == User.GetUserId());
        if (order is null) return NotFound();

        order.Complete(Actor.Buyer, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/feedback")]
    public async Task<ActionResult<object>> LeaveFeedback(int id, LeaveFeedbackRequest req)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();

        var fromUserId = User.GetUserId();
        var now = clock.GetUtcNow().UtcDateTime;
        var direction = FeedbackRules.Validate(order, fromUserId, req.Rating, now);

        if (await db.Feedbacks.AnyAsync(f => f.OrderId == order.Id && f.Direction == direction))
            throw new DomainException("feedback.duplicate", "Bạn đã đánh giá đơn hàng này rồi");

        var toUserId = direction == FeedbackDirection.BuyerToSeller ? order.SellerId : order.BuyerId;
        var feedback = new Feedback
        {
            OrderId = order.Id,
            FromUserId = fromUserId,
            ToUserId = toUserId,
            Direction = direction,
            Rating = req.Rating,
            Comment = req.Comment?.Trim() ?? "",
            CreatedAtUtc = now,
        };
        db.Feedbacks.Add(feedback);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            throw new DomainException("feedback.duplicate", "Bạn đã đánh giá đơn hàng này rồi");
        }

        return StatusCode(StatusCodes.Status201Created, new { id = feedback.Id });
    }

    [AllowAnonymous]
    [HttpGet("/api/sellers/{id:int}/feedback-summary")]
    public async Task<ActionResult<FeedbackSummary>> GetSellerFeedbackSummary(int id)
    {
        var ratings = await db.Feedbacks
            .AsNoTracking()
            .Where(f => f.ToUserId == id && f.Direction == FeedbackDirection.BuyerToSeller)
            .Select(f => f.Rating)
            .ToListAsync();

        return FeedbackScore.Calculate(ratings);
    }

    /// <summary>
    /// Báo cáo doanh thu người bán (PRN232 Ch3 Content Negotiation):
    /// trả JSON mặc định hoặc CSV nếu gửi Accept: text/csv.
    /// </summary>
    [HttpGet("/api/seller/sales-report")]
    public async Task<ActionResult<List<SalesReportRow>>> GetSalesReport([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var sellerId = User.GetUserId();
        var query = db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.SellerId == sellerId
                     && o.Status != OrderStatus.PendingPayment
                     && o.Status != OrderStatus.Cancelled);

        if (from is not null)
        {
            var fromUtc = DateTime.SpecifyKind(from.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAtUtc >= fromUtc);
        }
        if (to is not null)
        {
            var toUtc = DateTime.SpecifyKind(to.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAtUtc <= toUtc);
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

        var rows = orders.Select(o => new SalesReportRow(
            o.Id,
            o.CreatedAtUtc,
            o.Status,
            o.Subtotal,
            o.ShippingFee,
            o.Total,
            o.Items.Sum(i => i.Quantity))).ToList();

        return rows;
    }

    private async Task<List<OrderSummaryDto>> MapSummariesAsync(List<Order> orders)
    {
        var userIds = orders.SelectMany(o => new[] { o.BuyerId, o.SellerId }).Distinct().ToList();
        var names = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        return orders.Select(o => new OrderSummaryDto(
            o.Id,
            o.BuyerId,
            names.GetValueOrDefault(o.BuyerId, $"User #{o.BuyerId}"),
            o.SellerId,
            names.GetValueOrDefault(o.SellerId, $"Seller #{o.SellerId}"),
            o.Status,
            o.Subtotal,
            o.ShippingFee,
            o.Total,
            o.Carrier,
            o.TrackingNumber,
            o.CreatedAtUtc,
            o.PaidAtUtc,
            o.ShippedAtUtc,
            o.DeliveredAtUtc,
            o.CompletedAtUtc,
            o.CancelledAtUtc,
            o.Items.Select(i => new OrderItemDto(i.ListingId, i.TitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal)).ToList()
        )).ToList();
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
        => ex.InnerException is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627);
}
