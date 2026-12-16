using Chobay.Domain.Orders;

namespace Chobay.Api.Repositories;

public interface ICartRepository
{
    Task<List<CartItem>> GetByBuyerAsync(int buyerId);
    Task<CartItem?> FindItemAsync(int buyerId, int listingId);
    Task AddAsync(CartItem item);
    Task<bool> DeleteItemAsync(int buyerId, int listingId);
    Task RemoveItemsAsync(int buyerId, IEnumerable<int> listingIds);
    Task ClearBuyerCartAsync(int buyerId);
    Task SaveChangesAsync();
}
