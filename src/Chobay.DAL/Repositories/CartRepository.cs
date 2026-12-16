using Chobay.Api.Data;
using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Chobay.DAL.Repositories;

public class CartRepository(ChobayDbContext db) : ICartRepository
{
    public Task<List<CartItem>> GetByBuyerAsync(int buyerId)
        => db.CartItems
            .AsNoTracking()
            .Where(c => c.BuyerId == buyerId)
            .OrderBy(c => c.AddedAtUtc)
            .ToListAsync();

    public Task<CartItem?> FindItemAsync(int buyerId, int listingId)
        => db.CartItems.SingleOrDefaultAsync(c => c.BuyerId == buyerId && c.ListingId == listingId);

    public Task AddAsync(CartItem item)
    {
        db.CartItems.Add(item);
        return Task.CompletedTask;
    }

    public async Task<bool> DeleteItemAsync(int buyerId, int listingId)
    {
        var deleted = await db.CartItems
            .Where(c => c.BuyerId == buyerId && c.ListingId == listingId)
            .ExecuteDeleteAsync();

        return deleted > 0;
    }

    public Task ClearBuyerCartAsync(int buyerId)
        => db.CartItems
            .Where(c => c.BuyerId == buyerId)
            .ExecuteDeleteAsync();

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();
}
