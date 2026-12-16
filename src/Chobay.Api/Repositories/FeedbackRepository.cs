using Chobay.Api.Data;
using Chobay.Domain.Trust;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Repositories;

public class FeedbackRepository(ChobayDbContext db) : IFeedbackRepository
{
    public Task<List<Feedback>> GetByOrderAsync(int orderId)
        => db.Feedbacks
            .AsNoTracking()
            .Where(f => f.OrderId == orderId)
            .OrderBy(f => f.CreatedAtUtc)
            .ToListAsync();

    public Task<bool> ExistsAsync(int orderId, FeedbackDirection direction)
        => db.Feedbacks.AnyAsync(f => f.OrderId == orderId && f.Direction == direction);

    public Task<List<FeedbackRating>> GetSellerBuyerRatingsAsync(int sellerId)
        => db.Feedbacks
            .AsNoTracking()
            .Where(f => f.ToUserId == sellerId && f.Direction == FeedbackDirection.BuyerToSeller)
            .Select(f => f.Rating)
            .ToListAsync();

    public async Task<HashSet<int>> GetOrderIdsWithFeedbackByUserAsync(int fromUserId, IEnumerable<int> orderIds)
    {
        var ids = orderIds.Distinct().ToList();
        if (ids.Count == 0) return [];

        var result = await db.Feedbacks
            .AsNoTracking()
            .Where(f => f.FromUserId == fromUserId && ids.Contains(f.OrderId))
            .Select(f => f.OrderId)
            .ToListAsync();
        return result.ToHashSet();
    }

    public Task AddAsync(Feedback feedback)
    {
        db.Feedbacks.Add(feedback);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();

    public bool IsUniqueConstraintViolation(Exception ex)
        => ex is SqlException { Number: 2601 or 2627 }
        || ex.InnerException is SqlException { Number: 2601 or 2627 };
}
