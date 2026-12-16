using Chobay.Domain.Trust;

namespace Chobay.DAL.Repositories;

public interface IFeedbackRepository
{
    Task<List<Feedback>> GetByOrderAsync(int orderId);
    Task<bool> ExistsAsync(int orderId, FeedbackDirection direction);
    Task<List<FeedbackRating>> GetSellerBuyerRatingsAsync(int sellerId);
    Task AddAsync(Feedback feedback);
    Task SaveChangesAsync();
    bool IsUniqueConstraintViolation(Exception ex);
}
