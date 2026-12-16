using Chobay.Api.DTOs;
using Chobay.Api.Infrastructure;
using Chobay.Api.Repositories;
using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Microsoft.Extensions.Options;

namespace Chobay.Api.Services;

public interface IOrderService
{
    Task<List<OrderSummaryDto>> GetMyOrdersAsync(int buyerId);
    Task<OrderDetailDto?> GetByIdAsync(int id, int userId, AdminPermission permissions);
    Task<PayResponse?> PayAsync(int id, int buyerId, PayRequest req, string? idempotencyKey);
    Task<PayResponse?> ConfirmBankTransferAsync(int orderId, ConfirmBankTransferRequest req);
    Task<bool> CancelAsync(int id, int userId, AdminPermission permissions, CancelOrderRequest req);
    Task<List<OrderSummaryDto>> GetSellerOrdersAsync(int sellerId, OrderStatus? status);
    Task<bool> ShipAsync(int id, int sellerId, ShipOrderRequest req);
    Task<bool> ConfirmDeliveryAsync(int id, int buyerId);
    Task<bool> CompleteAsync(int id, int buyerId);
    Task<List<SalesReportRow>> GetSalesReportAsync(int sellerId, DateTime? from, DateTime? to);
}

public class OrderService(
    IOrderRepository orders,
    IPaymentRepository payments,
    IFeedbackRepository feedbacks,
    IListingRepository listings,
    IUserRepository users,
    IOptions<VietQrOptions> vietQrOptions,
    TimeProvider clock) : IOrderService
{
    public async Task<List<OrderSummaryDto>> GetMyOrdersAsync(int buyerId)
    {
        var list = await orders.GetByBuyerWithItemsAsync(buyerId);
        var fbOrderIds = await feedbacks.GetOrderIdsWithFeedbackByUserAsync(buyerId, list.Select(o => o.Id));
        return await MapSummariesAsync(list, users, fbOrderIds);
    }

    public async Task<OrderDetailDto?> GetByIdAsync(int id, int userId, AdminPermission permissions)
    {
        var order = await orders.FindByIdWithItemsAsync(id, asNoTracking: true);

        // Chống IDOR: không có quyền xem thì trả null để API trả 404, không lộ sự tồn tại của đơn hàng.
        if (order is null || !OrderAccessPolicy.CanView(order, userId, permissions))
            return null;

        var names = await users.GetDisplayNamesAsync([order.BuyerId, order.SellerId]);
        var payment = await payments.FindLatestSucceededByOrderAsync(order.Id);
        var feedbackList = await feedbacks.GetByOrderAsync(order.Id);

        VietQrInfoDto? vietQr = null;
        if (order.Status == OrderStatus.PendingPayment)
        {
            var opt = vietQrOptions.Value;
            var content = VietQrTransferRules.BuildTransferContent(order.Id);
            vietQr = new VietQrInfoDto(
                opt.BankCode,
                opt.BankName,
                opt.AccountNo,
                opt.AccountName,
                order.Total,
                content,
                opt.BuildQrImageUrl(order.Total, content));
        }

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
            payment is null ? null : new PaymentDto(payment.Id, payment.ProviderTxnId, payment.Method, payment.Amount, payment.CreatedAtUtc),
            feedbackList.Select(f => new FeedbackDto(f.Id, f.FromUserId, f.ToUserId, f.Direction, f.Rating, f.Comment, f.CreatedAtUtc)).ToList(),
            vietQr);
    }

    public async Task<PayResponse?> PayAsync(int id, int buyerId, PayRequest req, string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("payment.idempotency_key_required", "Thiếu header Idempotency-Key");

        var key = idempotencyKey.Trim();
        var order = await orders.FindByIdWithItemsAsync(id, asNoTracking: true);
        if (order is null || order.BuyerId != buyerId) return null;

        return await ExecutePaymentAsync(
            order,
            expectedAmount: order.Total,
            method: req.Method,
            idempotencyKey: key,
            providerTxnId: $"FT-{Guid.NewGuid():N}"[..14].ToUpperInvariant(),
            expiredMessage: "Đơn hàng đã quá hạn thanh toán 15 phút và đã được huỷ tự động");
    }

    public async Task<PayResponse?> ConfirmBankTransferAsync(int orderId, ConfirmBankTransferRequest req)
    {
        var bankTxnId = VietQrTransferRules.NormalizeBankTransactionId(req.BankTransactionId);
        var idemKey = VietQrTransferRules.BuildIdempotencyKey(bankTxnId);

        var order = await orders.FindByIdWithItemsAsync(orderId, asNoTracking: true);
        if (order is null) return null;

        return await ExecutePaymentAsync(
            order,
            expectedAmount: req.ReceivedAmount,
            method: PaymentMethod.VietQr,
            idempotencyKey: idemKey,
            providerTxnId: bankTxnId,
            expiredMessage: "Đơn hàng đã quá hạn thanh toán 15 phút và đã được huỷ tự động. Nếu khách đã chuyển khoản muộn, vui lòng hoàn tiền thủ công cho khách.");
    }

    private async Task<PayResponse> ExecutePaymentAsync(
        Order order,
        decimal expectedAmount,
        PaymentMethod method,
        string idempotencyKey,
        string providerTxnId,
        string expiredMessage)
    {
        // Idempotency: nếu đã xử lý với cùng Idempotency-Key cho đơn này → trả lại kết quả cũ; khác đơn → 409 chống dùng lại mã giao dịch.
        var existing = await payments.FindByIdempotencyKeyAsync(idempotencyKey);
        if (existing is not null)
        {
            if (existing.OrderId != order.Id)
                throw new DomainException("payment.duplicate_key", "Mã giao dịch / Idempotency-Key đã được dùng cho đơn hàng khác");
            return new PayResponse(existing.Id, existing.ProviderTxnId);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await orders.BeginTransactionAsync();

        // Chặn xác nhận nếu đơn đã quá hạn 15 phút; huỷ nguyên tử + hoàn kho ngay để tránh giao nhầm hàng đã trả về kho.
        if (PaymentExpiryPolicy.IsExpired(order, now, PaymentExpiryPolicy.DefaultWindow))
        {
            var cancelled = await orders.TryCancelPendingAtomicAsync(order.Id, "Quá hạn thanh toán 15 phút", now);
            if (cancelled)
            {
                foreach (var item in order.Items)
                    await listings.RestockAtomicAsync(item.ListingId, item.Quantity);
                await tx.CommitAsync();
            }
            else
            {
                await tx.RollbackAsync();
            }

            throw new DomainException("payment.order_expired", expiredMessage);
        }

        // Kiểm tra trạng thái PendingPayment + khớp số tiền tuyệt đối theo Order.Total ở server.
        PaymentRules.EnsurePayable(order, expectedAmount);
        order.MarkPaid(now);

        // Chuyển trạng thái nguyên tử để tránh race condition với thao tác Huỷ đơn của buyer hoặc background job.
        var marked = await orders.TryMarkPaidAtomicAsync(order.Id, now);
        if (!marked)
        {
            await tx.RollbackAsync();
            throw new DomainException("payment.order_not_payable", "Trạng thái đơn hàng vừa thay đổi, không thể xác nhận thanh toán");
        }

        var payment = new Payment
        {
            OrderId = order.Id,
            Amount = order.Total,
            Method = method,
            Status = PaymentStatus.Succeeded,
            IdempotencyKey = idempotencyKey,
            ProviderTxnId = providerTxnId,
            CreatedAtUtc = now,
        };
        await payments.AddAsync(payment);

        try
        {
            await orders.SaveChangesAsync();
            await tx.CommitAsync();
            return new PayResponse(payment.Id, payment.ProviderTxnId);
        }
        catch (Exception ex) when (payments.IsUniqueConstraintViolation(ex))
        {
            await tx.RollbackAsync();
            var retryExisting = await payments.FindByIdempotencyKeyAsync(idempotencyKey);
            if (retryExisting is not null && retryExisting.OrderId == order.Id)
                return new PayResponse(retryExisting.Id, retryExisting.ProviderTxnId);
            if (retryExisting is not null)
                throw new DomainException("payment.duplicate_key", "Mã giao dịch / Idempotency-Key đã được dùng cho đơn hàng khác");
            throw;
        }
    }

    public async Task<bool> CancelAsync(int id, int userId, AdminPermission permissions, CancelOrderRequest req)
    {
        var order = await orders.FindByIdWithItemsAsync(id);
        if (order is null) return false;

        Actor actor;
        if (order.BuyerId == userId)
            actor = Actor.Buyer;
        else if (order.SellerId == userId)
            actor = Actor.Seller;
        else if (Permissions.HasAll(permissions, AdminPermission.ResolveDisputes))
            actor = Actor.Admin;
        else
            return false;

        var now = clock.GetUtcNow().UtcDateTime;
        var originalStatus = order.Status;
        order.Cancel(actor, req.Reason, now);

        await using var tx = await orders.BeginTransactionAsync();

        // Cập nhật trạng thái nguyên tử kèm điều kiện Status == originalStatus để tránh huỷ trùng hoặc huỷ đơn vừa đổi trạng thái.
        var updated = await orders.TryCancelFromStatusAtomicAsync(order.Id, originalStatus, order.CancelReason!, now);
        if (!updated)
        {
            await tx.RollbackAsync();
            throw new DomainException("order.invalid_transition", "Trạng thái đơn hàng vừa thay đổi, không thể huỷ");
        }

        foreach (var item in order.Items)
        {
            await listings.RestockAtomicAsync(item.ListingId, item.Quantity);
        }

        await tx.CommitAsync();
        return true;
    }

    public async Task<List<OrderSummaryDto>> GetSellerOrdersAsync(int sellerId, OrderStatus? status)
    {
        var list = await orders.GetBySellerWithItemsAsync(sellerId, status);
        var fbOrderIds = await feedbacks.GetOrderIdsWithFeedbackByUserAsync(sellerId, list.Select(o => o.Id));
        return await MapSummariesAsync(list, users, fbOrderIds);
    }

    public async Task<bool> ShipAsync(int id, int sellerId, ShipOrderRequest req)
    {
        var order = await orders.FindByIdAndSellerAsync(id, sellerId);
        if (order is null) return false;

        order.MarkShipped(req.Carrier, req.TrackingNumber, clock.GetUtcNow().UtcDateTime);
        await orders.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ConfirmDeliveryAsync(int id, int buyerId)
    {
        var order = await orders.FindByIdAndBuyerAsync(id, buyerId);
        if (order is null) return false;

        order.ConfirmDelivered(Actor.Buyer, clock.GetUtcNow().UtcDateTime);
        await orders.SaveChangesAsync();
        return true;
    }

    public async Task<bool> CompleteAsync(int id, int buyerId)
    {
        var order = await orders.FindByIdAndBuyerAsync(id, buyerId);
        if (order is null) return false;

        order.Complete(Actor.Buyer, clock.GetUtcNow().UtcDateTime);
        await orders.SaveChangesAsync();
        return true;
    }

    public async Task<List<SalesReportRow>> GetSalesReportAsync(int sellerId, DateTime? from, DateTime? to)
    {
        var list = await orders.GetSellerRevenueOrdersAsync(sellerId, from, to);

        return list.Select(o => new SalesReportRow(
            o.Id,
            o.CreatedAtUtc,
            o.Status,
            o.Subtotal,
            o.ShippingFee,
            o.Total,
            o.Items.Sum(i => i.Quantity))).ToList();
    }

    internal static async Task<List<OrderSummaryDto>> MapSummariesAsync(List<Order> orderList, IUserRepository users, HashSet<int>? feedbackOrderIds = null)
    {
        var userIds = orderList.SelectMany(o => new[] { o.BuyerId, o.SellerId }).Distinct();
        var names = await users.GetDisplayNamesAsync(userIds);

        return orderList.Select(o => new OrderSummaryDto(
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
            o.Items.Select(i => new OrderItemDto(i.ListingId, i.TitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
            HasLeftFeedback: feedbackOrderIds?.Contains(o.Id) ?? false,
            CancelReason: o.CancelReason
        )).ToList();
    }
}
