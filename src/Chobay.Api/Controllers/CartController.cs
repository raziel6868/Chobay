using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record CartLineDto(
    int ListingId,
    string Title,
    decimal UnitPrice,
    int Quantity,
    int AvailableStock,
    decimal ShippingFee,
    decimal LineTotal,
    string? ThumbnailUrl,
    bool IsPurchasable);

public record CartSellerGroupDto(
    int SellerId,
    string SellerName,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    List<CartLineDto> Items);

public record CartDto(
    List<CartSellerGroupDto> Groups,
    int TotalItems,
    decimal GrandTotal);

public record AddToCartRequest(int ListingId, int Quantity);

public record UpdateCartItemRequest(int Quantity);

[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController(ChobayDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CartDto>> Get()
    {
        var buyerId = User.GetUserId();
        var now = clock.GetUtcNow().UtcDateTime;

        var cartItems = await db.CartItems
            .AsNoTracking()
            .Where(c => c.BuyerId == buyerId)
            .OrderBy(c => c.AddedAtUtc)
            .ToListAsync();

        if (cartItems.Count == 0)
            return new CartDto([], 0, 0m);

        var listingIds = cartItems.Select(c => c.ListingId).ToList();
        var listings = await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Include(l => l.Images)
            .Where(l => listingIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id);

        var sellerIds = listings.Values.Select(l => l.SellerId).Distinct().ToList();
        var sellerNames = await db.Users
            .AsNoTracking()
            .Where(u => sellerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        var groups = cartItems
            .Where(c => listings.ContainsKey(c.ListingId))
            .Select(c =>
            {
                var l = listings[c.ListingId];
                var unitPrice = PriceSchedule.CurrentPrice(l.Prices, now) ?? 0m;
                return new
                {
                    Listing = l,
                    CartItem = c,
                    UnitPrice = unitPrice,
                    Line = new CartLineDto(
                        l.Id,
                        l.Title,
                        unitPrice,
                        c.Quantity,
                        l.Stock.Quantity,
                        l.ShippingFee,
                        Math.Round(unitPrice * c.Quantity, 2, MidpointRounding.AwayFromZero),
                        l.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                        l.IsPurchasable)
                };
            })
            .GroupBy(x => x.Listing.SellerId)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var items = g.Select(x => x.Line).ToList();
                var subtotal = Math.Round(items.Sum(i => i.LineTotal), 2, MidpointRounding.AwayFromZero);
                var shipping = Math.Round(items.Max(i => i.ShippingFee), 2, MidpointRounding.AwayFromZero);
                var total = Math.Round(subtotal + shipping, 2, MidpointRounding.AwayFromZero);
                return new CartSellerGroupDto(g.Key, sellerNames.GetValueOrDefault(g.Key, $"Seller #{g.Key}"), subtotal, shipping, total, items);
            })
            .ToList();

        var totalItems = groups.SelectMany(g => g.Items).Sum(i => i.Quantity);
        var grandTotal = groups.Sum(g => g.Total);
        return new CartDto(groups, totalItems, grandTotal);
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem(AddToCartRequest req)
    {
        if (req.Quantity < 1)
            throw new DomainException("cart.invalid_quantity", "Số lượng phải ít nhất là 1");

        var buyerId = User.GetUserId();
        var listing = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == req.ListingId);
        if (listing is null) return NotFound();

        if (listing.SellerId == buyerId)
            throw new DomainException("cart.own_listing", "Không thể thêm sản phẩm của chính mình vào giỏ");

        if (!listing.IsPurchasable)
            throw new DomainException("stock.not_active", "Sản phẩm hiện không thể mua");

        var existing = await db.CartItems
            .SingleOrDefaultAsync(c => c.BuyerId == buyerId && c.ListingId == req.ListingId);

        var newQty = (existing?.Quantity ?? 0) + req.Quantity;
        if (newQty > listing.Stock.Quantity)
            throw new DomainException("stock.insufficient", "Số lượng trong giỏ vượt quá tồn kho hiện có");

        if (existing is null)
        {
            db.CartItems.Add(new CartItem
            {
                BuyerId = buyerId,
                ListingId = req.ListingId,
                Quantity = req.Quantity,
                AddedAtUtc = clock.GetUtcNow().UtcDateTime,
            });
        }
        else
        {
            existing.Quantity = newQty;
        }

        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("items/{listingId:int}")]
    public async Task<IActionResult> UpdateItem(int listingId, UpdateCartItemRequest req)
    {
        if (req.Quantity < 1)
            throw new DomainException("cart.invalid_quantity", "Số lượng phải ít nhất là 1");

        var buyerId = User.GetUserId();
        var existing = await db.CartItems.SingleOrDefaultAsync(c => c.BuyerId == buyerId && c.ListingId == listingId);
        if (existing is null) return NotFound();

        var listing = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == listingId);
        if (listing is null || !listing.IsPurchasable)
            throw new DomainException("stock.not_active", "Sản phẩm hiện không thể mua");

        if (req.Quantity > listing.Stock.Quantity)
            throw new DomainException("stock.insufficient", "Số lượng yêu cầu vượt quá tồn kho hiện có");

        existing.Quantity = req.Quantity;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("items/{listingId:int}")]
    public async Task<IActionResult> RemoveItem(int listingId)
    {
        var buyerId = User.GetUserId();
        var deleted = await db.CartItems
            .Where(c => c.BuyerId == buyerId && c.ListingId == listingId)
            .ExecuteDeleteAsync();

        return deleted == 0 ? NotFound() : NoContent();
    }
}
