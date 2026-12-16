using Chobay.Api.DTOs;
using Chobay.Domain.Listings;

namespace Chobay.Api.Repositories;

public interface IListingRepository
{
    Task<Listing?> FindByIdAsync(int id);
    Task<Listing?> FindByIdWithDetailsAsync(int id);
    Task<Listing?> FindOwnedAsync(int id, int sellerId);
    Task<Listing?> FindOwnedWithPricesAsync(int id, int sellerId);
    Task<Listing?> FindOwnedWithImagesAsync(int id, int sellerId);
    Task<List<Listing>> GetBySellerWithDetailsAsync(int sellerId);
    Task<List<Listing>> GetByIdsWithDetailsAsync(IEnumerable<int> ids);
    Task<List<Listing>> GetAllWithPricesAsync();
    Task<int> CountActiveAsync();
    Task<int> CountAllAsync();
    IQueryable<ListingODataDto> QueryCatalogOData(DateTime nowUtc);
    Task<bool> TryReserveStockAtomicAsync(int listingId, int quantity);
    Task RestockAtomicAsync(int listingId, int quantity, CancellationToken ct = default);
    Task<int> PauseAllActiveBySellerAtomicAsync(int sellerId);
    Task AddAsync(Listing listing);
    Task SaveChangesAsync();
}
