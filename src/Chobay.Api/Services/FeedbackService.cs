using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Common;
using Chobay.Domain.Trust;

namespace Chobay.Api.Services;

public interface IFeedbackService
{
    Task<int?> LeaveFeedbackAsync(int orderId, int fromUserId, LeaveFeedbackRequest req);
    Task<FeedbackSummary> GetSellerFeedbackSummaryAsync(int sellerId);
}

public class FeedbackService(
    IOrderRepository orders,
    IFeedbackRepository feedbacks,
    TimeProvider clock) : IFeedbackService
{
    public async Task<int?> LeaveFeedbackAsync(int orderId, int fromUserId, LeaveFeedbackRequest req)
    {
        var order = await orders.FindByIdAsync(orderId);
        if (order is null) return null;

        var now = clock.GetUtcNow().UtcDateTime;
        var direction = FeedbackRules.Validate(order, fromUserId, req.Rating, now);

        if (await feedbacks.ExistsAsync(order.Id, direction))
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
        await feedbacks.AddAsync(feedback);

        try
        {
            await feedbacks.SaveChangesAsync();
        }
        catch (Exception ex) when (feedbacks.IsUniqueConstraintViolation(ex))
        {
            throw new DomainException("feedback.duplicate", "Bạn đã đánh giá đơn hàng này rồi");
        }

        return feedback.Id;
    }

    public async Task<FeedbackSummary> GetSellerFeedbackSummaryAsync(int sellerId)
    {
        var ratings = await feedbacks.GetSellerBuyerRatingsAsync(sellerId);
        return FeedbackScore.Calculate(ratings);
    }
}
