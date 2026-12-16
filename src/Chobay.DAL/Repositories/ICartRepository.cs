using Chobay.Domain.Orders;

namespace Chobay.DAL.Repositories;

public interface ICartRepository
{
    Task<List<CartItem>> GetByBuyerAsync(int buyerId);
    Task<CartItem?> FindItemAsync(int buyerId, int listingId);
    Task AddAsync(CartItem item);
    Task<bool> DeleteItemAsync(int buyerId, int listingId);
    Task ClearBuyerCartAsync(int buyerId);
    Task SaveChangesAsync();
}
