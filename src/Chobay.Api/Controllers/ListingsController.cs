using System.ComponentModel.DataAnnotations;
using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record CreateListingRequest(
    int CategoryId,
    [Required] string Title,
    string? Description,
    ItemCondition Condition,
    decimal Price,
    int Quantity,
    decimal ShippingFee);

public record ChangePriceRequest(decimal Price, DateTime EffectiveFromUtc);

public record ListingPriceDto(decimal Price, DateTime EffectiveFromUtc);

public record ListingImageDto(int Id, string Url, int SortOrder);

public record ListingDetailDto(
    int Id,
    string Title,
    string Description,
    ItemCondition Condition,
    ListingStatus Status,
    int SellerId,
    string SellerName,
    int CategoryId,
    string CategoryName,
    decimal? CurrentPrice,
    decimal? PreviousPrice,
    int Quantity,
    bool IsActive,
    bool IsPurchasable,
    decimal ShippingFee,
    List<ListingImageDto> Images,
    List<ListingPriceDto> Prices);

public record SellerListingDto(
    int Id,
    string Title,
    int CategoryId,
    string CategoryName,
    ItemCondition Condition,
    ListingStatus Status,
    decimal? CurrentPrice,
    decimal? PreviousPrice,
    int Quantity,
    int RawStock,
    bool IsActive,
    bool IsPurchasable,
    decimal ShippingFee,
    DateTime CreatedAtUtc,
    string? ThumbnailUrl,
    List<ListingPriceDto> PriceHistory);

[ApiController]
[Route("api/listings")]
public class ListingsController(ChobayDbContext db, TimeProvider clock) : ControllerBase
{
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<object>> Create(CreateListingRequest req)
    {
        var user = await db.Users.FindAsync(User.GetUserId());
        if (user is null) return Unauthorized();

        var categoryExists = await db.Categories.AnyAsync(c => c.Id == req.CategoryId);
        if (!categoryExists)
            throw new DomainException("listing.invalid_category", "Danh mục không tồn tại");

        var now = clock.GetUtcNow().UtcDateTime;
        var listing = Listing.CreateDraft(
            user.Id,
            user.IsSellerVerified,
            req.CategoryId,
            req.Title,
            req.Description ?? "",
            req.Condition,
            req.Price,
            req.Quantity,
            req.ShippingFee,
            now);

        // Ảnh minh hoạ mặc định theo danh mục để hiển thị trên giao diện.
        var defaultImageUrl = req.CategoryId switch
        {
            1 => "/images/products/iphone13.jpg",
            2 => "/images/products/thinkpad.jpg",
            3 => "/images/products/tech-books.jpg",
            4 => "/images/products/levis-jacket.jpg",
            5 => "/images/products/rice-cooker.jpg",
            6 => "/images/products/orient-watch.jpg",
            _ => "/images/products/keychron-k2.jpg",
        };
        listing.Images.Add(new ListingImage
        {
            Url = defaultImageUrl,
            SortOrder = 0,
        });

        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = listing.Id }, new { id = listing.Id });
    }

    [Authorize]
    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id)
    {
        var listing = await FindOwnedListingAsync(id);
        if (listing is null) return NotFound();

        listing.Publish();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:int}/pause")]
    public async Task<IActionResult> Pause(int id)
    {
        var listing = await FindOwnedListingAsync(id);
        if (listing is null) return NotFound();

        listing.Pause();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:int}/resume")]
    public async Task<IActionResult> Resume(int id)
    {
        var listing = await FindOwnedListingAsync(id);
        if (listing is null) return NotFound();

        listing.Resume();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:int}/end")]
    public async Task<IActionResult> End(int id)
    {
        var listing = await FindOwnedListingAsync(id);
        if (listing is null) return NotFound();

        listing.End();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:int}/prices")]
    public async Task<IActionResult> ChangePrice(int id, ChangePriceRequest req)
    {
        var listing = await db.Listings
            .Include(l => l.Prices)
            .SingleOrDefaultAsync(l => l.Id == id && l.SellerId == User.GetUserId());
        if (listing is null) return NotFound();

        var effectiveUtc = req.EffectiveFromUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(req.EffectiveFromUtc, DateTimeKind.Utc)
            : req.EffectiveFromUtc.ToUniversalTime();

        listing.ChangePrice(req.Price, effectiveUtc, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ListingDetailDto>> GetById(int id)
    {
        var listing = await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .SingleOrDefaultAsync(l => l.Id == id);
        if (listing is null) return NotFound();

        int? callerId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        if (listing.Status != ListingStatus.Published && callerId != listing.SellerId)
            return NotFound();

        var sellerName = await db.Users
            .Where(u => u.Id == listing.SellerId)
            .Select(u => u.DisplayName)
            .SingleAsync();
        var categoryName = await db.Categories
            .Where(c => c.Id == listing.CategoryId)
            .Select(c => c.Name)
            .SingleAsync();

        var now = clock.GetUtcNow().UtcDateTime;
        return new ListingDetailDto(
            listing.Id,
            listing.Title,
            listing.Description,
            listing.Condition,
            listing.Status,
            listing.SellerId,
            sellerName,
            listing.CategoryId,
            categoryName,
            PriceSchedule.CurrentPrice(listing.Prices, now),
            PriceSchedule.PreviousPrice(listing.Prices, now),
            listing.Stock.Quantity,
            listing.Stock.IsActive,
            listing.IsPurchasable,
            listing.ShippingFee,
            listing.Images.OrderBy(i => i.SortOrder).Select(i => new ListingImageDto(i.Id, i.Url, i.SortOrder)).ToList(),
            listing.Prices.OrderByDescending(p => p.EffectiveFromUtc).Select(p => new ListingPriceDto(p.Price, p.EffectiveFromUtc)).ToList());
    }

    [Authorize]
    [HttpGet("/api/seller/listings")]
    public async Task<ActionResult<List<SellerListingDto>>> GetMyListings()
    {
        var sellerId = User.GetUserId();
        var now = clock.GetUtcNow().UtcDateTime;

        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
        var listings = await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .Where(l => l.SellerId == sellerId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        return listings.Select(l => new SellerListingDto(
            l.Id,
            l.Title,
            l.CategoryId,
            categories.GetValueOrDefault(l.CategoryId, ""),
            l.Condition,
            l.Status,
            PriceSchedule.CurrentPrice(l.Prices, now),
            PriceSchedule.PreviousPrice(l.Prices, now),
            l.Stock.Quantity,
            l.Stock.Raw,
            l.Stock.IsActive,
            l.IsPurchasable,
            l.ShippingFee,
            l.CreatedAtUtc,
            l.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
            l.Prices.OrderByDescending(p => p.EffectiveFromUtc).Select(p => new ListingPriceDto(p.Price, p.EffectiveFromUtc)).ToList()
        )).ToList();
    }

    private Task<Listing?> FindOwnedListingAsync(int id)
    {
        var sellerId = User.GetUserId();
        return db.Listings.SingleOrDefaultAsync(l => l.Id == id && l.SellerId == sellerId);
    }
}
