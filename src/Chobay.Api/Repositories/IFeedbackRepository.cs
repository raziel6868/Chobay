using Chobay.Domain.Trust;

namespace Chobay.Api.Repositories;

public interface IFeedbackRepository
{
    Task<List<Feedback>> GetByOrderAsync(int orderId);
    Task<bool> ExistsAsync(int orderId, FeedbackDirection direction);
    Task<List<FeedbackRating>> GetSellerBuyerRatingsAsync(int sellerId);
    Task<HashSet<int>> GetOrderIdsWithFeedbackByUserAsync(int fromUserId, IEnumerable<int> orderIds);
    Task AddAsync(Feedback feedback);
    Task SaveChangesAsync();
    bool IsUniqueConstraintViolation(Exception ex);
}
