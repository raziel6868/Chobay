using Chobay.Api.Data;
using Chobay.Api.DTOs;
using Chobay.Domain.Listings;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Repositories;

public class ListingRepository(ChobayDbContext db) : IListingRepository
{
    public Task<Listing?> FindByIdAsync(int id)
        => db.Listings.FindAsync(id).AsTask();

    public Task<Listing?> FindByIdWithDetailsAsync(int id)
        => db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .SingleOrDefaultAsync(l => l.Id == id);

    public Task<Listing?> FindOwnedAsync(int id, int sellerId)
        => db.Listings.SingleOrDefaultAsync(l => l.Id == id && l.SellerId == sellerId);

    public Task<Listing?> FindOwnedWithPricesAsync(int id, int sellerId)
        => db.Listings
            .Include(l => l.Prices)
            .SingleOrDefaultAsync(l => l.Id == id && l.SellerId == sellerId);

    public Task<Listing?> FindOwnedWithImagesAsync(int id, int sellerId)
        => db.Listings
            .Include(l => l.Images)
            .SingleOrDefaultAsync(l => l.Id == id && l.SellerId == sellerId);

    public Task<List<Listing>> GetBySellerWithDetailsAsync(int sellerId)
        => db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .Where(l => l.SellerId == sellerId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

    public async Task<List<Listing>> GetByIdsWithDetailsAsync(IEnumerable<int> ids)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0) return [];

        return await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .Where(l => idList.Contains(l.Id))
            .ToListAsync();
    }

    public Task<List<Listing>> GetAllWithPricesAsync()
        => db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

    public Task<int> CountActiveAsync()
        // Stock >= 0 nghĩa là đang bán (lật bit).
        => db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM Listings WHERE Status = {(int)ListingStatus.Published} AND Stock >= 0")
            .SingleAsync();

    public Task<int> CountAllAsync()
        => db.Listings.CountAsync();

    public IQueryable<ListingODataDto> QueryCatalogOData(DateTime nowUtc)
        => db.Database.SqlQuery<ListingODataDto>($@"
            SELECT
                l.Id,
                l.SellerId,
                u.DisplayName AS SellerName,
                l.CategoryId,
                c.Name AS CategoryName,
                l.Title,
                CASE l.Condition
                    WHEN 0 THEN 'New'
                    WHEN 1 THEN 'Used'
                    WHEN 2 THEN 'Refurbished'
                    ELSE 'ForParts'
                END AS Condition,
                l.ShippingFee,
                l.Stock AS Quantity,
                cp.Price AS CurrentPrice,
                pp.Price AS PreviousPrice,
                CASE
                    WHEN refp.LowestPrior30d IS NOT NULL
                         AND cp.EffectiveFromUtc >= DATEADD(DAY, -30, {nowUtc})
                         AND refp.LowestPrior30d > 0
                         AND cp.Price < refp.LowestPrior30d
                         AND (refp.LowestPrior30d - cp.Price) >= (refp.LowestPrior30d * 0.05)
                    THEN refp.LowestPrior30d
                    ELSE CAST(NULL AS decimal(18, 2))
                END AS DiscountReferencePrice,
                img.Url AS ThumbnailUrl,
                l.CreatedAtUtc
            FROM Listings l
            INNER JOIN Users u ON u.Id = l.SellerId
            INNER JOIN Categories c ON c.Id = l.CategoryId
            OUTER APPLY (
                SELECT TOP 1 p.Price, p.EffectiveFromUtc
                FROM ListingPrices p
                WHERE p.ListingId = l.Id AND p.EffectiveFromUtc <= {nowUtc}
                ORDER BY p.EffectiveFromUtc DESC
            ) cp
            OUTER APPLY (
                SELECT TOP 1 p2.Price
                FROM ListingPrices p2
                WHERE p2.ListingId = l.Id
                  AND p2.EffectiveFromUtc <= {nowUtc}
                  AND (cp.EffectiveFromUtc IS NULL OR p2.EffectiveFromUtc < cp.EffectiveFromUtc)
                ORDER BY p2.EffectiveFromUtc DESC
            ) pp
            OUTER APPLY (
                SELECT MIN(p3.Price) AS LowestPrior30d
                FROM ListingPrices p3
                WHERE p3.ListingId = l.Id
                  AND cp.EffectiveFromUtc IS NOT NULL
                  AND p3.EffectiveFromUtc < cp.EffectiveFromUtc
                  AND p3.EffectiveFromUtc >= ISNULL(
                      (
                          SELECT MAX(p4.EffectiveFromUtc)
                          FROM ListingPrices p4
                          WHERE p4.ListingId = l.Id
                            AND p4.EffectiveFromUtc <= DATEADD(DAY, -30, cp.EffectiveFromUtc)
                      ),
                      DATEADD(DAY, -30, cp.EffectiveFromUtc)
                  )
            ) refp
            OUTER APPLY (
                SELECT TOP 1 i.Url
                FROM ListingImages i
                WHERE i.ListingId = l.Id
                ORDER BY i.SortOrder ASC
            ) img
            WHERE l.Status = 1 AND l.Stock >= 0 AND cp.Price IS NOT NULL");

    public async Task<bool> TryReserveStockAtomicAsync(int listingId, int quantity)
    {
        // Tin tạm ngừng có Stock < 0, nên điều kiện Stock >= @q
        // kiểm tra ĐỒNG THỜI "đang bán" và "đủ số lượng" ngay trong một câu UPDATE nguyên tử.
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Listings
            SET Stock = Stock - {quantity}
            WHERE Id = {listingId}
              AND Status = {(int)ListingStatus.Published}
              AND Stock >= {quantity}");

        return affected > 0;
    }

    public Task RestockAtomicAsync(int listingId, int quantity, CancellationToken ct = default)
        // Hoàn kho nguyên tử theo quy ước lật bit (đang bán thì +q, tạm ngừng thì -q).
        => db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Listings
            SET Stock = CASE WHEN Stock >= 0 THEN Stock + {quantity} ELSE Stock - {quantity} END
            WHERE Id = {listingId}", ct);

    public Task<int> PauseAllActiveBySellerAtomicAsync(int sellerId)
        // Khoá tài khoản → lật bit Stock sang âm để tạm ngừng toàn bộ tin đang bán của seller.
        => db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Listings
            SET Stock = ~Stock
            WHERE SellerId = {sellerId}
              AND Status = {(int)ListingStatus.Published}
              AND Stock >= 0");

    public Task AddAsync(Listing listing)
    {
        db.Listings.Add(listing);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();
}
