using Chobay.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public class ListingODataDto
{
    public int Id { get; set; }
    public int SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string Title { get; set; } = "";
    public string Condition { get; set; } = "";
    public decimal ShippingFee { get; set; }
    public int Quantity { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal? PreviousPrice { get; set; }
    public string? ThumbnailUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

[Route("odata")]
public class ListingsODataController(ChobayDbContext db, TimeProvider clock) : ODataController
{
    /// <summary>
    /// OData endpoint (BR-CAT-02): chỉ trả tin Published (Status = 1) và đang bán (Stock >= 0).
    /// Tận dụng dấu của cột Stock (bài giảng lật bit): Stock >= 0 nghĩa là đang kinh doanh.
    /// </summary>
    [HttpGet("Listings")]
    [EnableQuery(
        MaxTop = 50,
        AllowedQueryOptions = AllowedQueryOptions.Filter
                            | AllowedQueryOptions.OrderBy
                            | AllowedQueryOptions.Top
                            | AllowedQueryOptions.Skip
                            | AllowedQueryOptions.Count
                            | AllowedQueryOptions.Select)]
    public IQueryable<ListingODataDto> Get()
    {
        var now = clock.GetUtcNow().UtcDateTime;

        return db.Database.SqlQuery<ListingODataDto>($@"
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
                img.Url AS ThumbnailUrl,
                l.CreatedAtUtc
            FROM Listings l
            INNER JOIN Users u ON u.Id = l.SellerId
            INNER JOIN Categories c ON c.Id = l.CategoryId
            OUTER APPLY (
                SELECT TOP 1 p.Price, p.EffectiveFromUtc
                FROM ListingPrices p
                WHERE p.ListingId = l.Id AND p.EffectiveFromUtc <= {now}
                ORDER BY p.EffectiveFromUtc DESC
            ) cp
            OUTER APPLY (
                SELECT TOP 1 p2.Price
                FROM ListingPrices p2
                WHERE p2.ListingId = l.Id
                  AND p2.EffectiveFromUtc <= {now}
                  AND (cp.EffectiveFromUtc IS NULL OR p2.EffectiveFromUtc < cp.EffectiveFromUtc)
                ORDER BY p2.EffectiveFromUtc DESC
            ) pp
            OUTER APPLY (
                SELECT TOP 1 i.Url
                FROM ListingImages i
                WHERE i.ListingId = l.Id
                ORDER BY i.SortOrder ASC
            ) img
            WHERE l.Status = 1 AND l.Stock >= 0 AND cp.Price IS NOT NULL");
    }
}
