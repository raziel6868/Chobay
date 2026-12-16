using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;

namespace Chobay.Api.Services;

public interface ICartService
{
    Task<CartDto> GetAsync(int buyerId);
    Task AddItemAsync(int buyerId, AddToCartRequest req);
    Task UpdateItemAsync(int buyerId, int listingId, UpdateCartItemRequest req);
    Task RemoveItemAsync(int buyerId, int listingId);
}

public class CartService(
    ICartRepository cart,
    IListingRepository listings,
    IUserRepository users,
    TimeProvider clock) : ICartService
{
    public async Task<CartDto> GetAsync(int buyerId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cartItems = await cart.GetByBuyerAsync(buyerId);
        if (cartItems.Count == 0)
            return new CartDto([], 0, 0m);

        var listingList = await listings.GetByIdsWithDetailsAsync(cartItems.Select(c => c.ListingId));
        var listingMap = listingList.ToDictionary(l => l.Id);

        var sellerIds = listingMap.Values.Select(l => l.SellerId).Distinct();
        var sellerNames = await users.GetDisplayNamesAsync(sellerIds);

        var groups = cartItems
            .Where(c => listingMap.ContainsKey(c.ListingId))
            .Select(c =>
            {
                var l = listingMap[c.ListingId];
                var unitPrice = PriceSchedule.CurrentPrice(l.Prices, now) ?? 0m;
                return new
                {
                    Listing = l,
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
                return new CartSellerGroupDto(
                    g.Key,
                    sellerNames.GetValueOrDefault(g.Key, $"Seller #{g.Key}"),
                    subtotal,
                    shipping,
                    total,
                    items);
            })
            .ToList();

        var totalItems = groups.SelectMany(g => g.Items).Sum(i => i.Quantity);
        var grandTotal = groups.Sum(g => g.Total);
        return new CartDto(groups, totalItems, grandTotal);
    }

    public async Task AddItemAsync(int buyerId, AddToCartRequest req)
    {
        if (req.Quantity < 1)
            throw new DomainException("cart.invalid_quantity", "Số lượng phải ít nhất là 1");

        var listing = await listings.FindByIdAsync(req.ListingId);
        if (listing is null)
            throw new DomainException("listing.not_found", "Sản phẩm không tồn tại");

        if (listing.SellerId == buyerId)
            throw new DomainException("cart.own_listing", "Không thể thêm sản phẩm của chính mình vào giỏ");

        if (!listing.IsPurchasable)
            throw new DomainException("stock.not_active", "Sản phẩm hiện không thể mua");

        var existing = await cart.FindItemAsync(buyerId, req.ListingId);
        var currentInCart = existing?.Quantity ?? 0;
        var newQty = currentInCart + req.Quantity;
        if (newQty > listing.Stock.Quantity)
        {
            var msg = currentInCart >= listing.Stock.Quantity
                ? $"Bạn đã thêm tối đa số lượng hiện có ({listing.Stock.Quantity} sản phẩm) vào giỏ hàng."
                : currentInCart > 0
                    ? $"Trong giỏ đã có {currentInCart} sản phẩm; bạn chỉ có thể thêm tối đa {listing.Stock.Quantity - currentInCart} sản phẩm nữa (tồn kho hiện còn {listing.Stock.Quantity})."
                    : $"Số lượng yêu cầu vượt quá tồn kho hiện có ({listing.Stock.Quantity} sản phẩm).";
            throw new DomainException("stock.insufficient", msg);
        }

        if (existing is null)
        {
            await cart.AddAsync(new CartItem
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

        await cart.SaveChangesAsync();
    }

    public async Task UpdateItemAsync(int buyerId, int listingId, UpdateCartItemRequest req)
    {
        if (req.Quantity < 1)
            throw new DomainException("cart.invalid_quantity", "Số lượng phải ít nhất là 1");

        var existing = await cart.FindItemAsync(buyerId, listingId);
        if (existing is null)
            throw new DomainException("cart.not_found", "Sản phẩm không có trong giỏ hàng");

        var listing = await listings.FindByIdAsync(listingId);
        if (listing is null || !listing.IsPurchasable)
            throw new DomainException("stock.not_active", "Sản phẩm hiện không thể mua");

        if (req.Quantity > listing.Stock.Quantity)
            throw new DomainException("stock.insufficient", "Số lượng yêu cầu vượt quá tồn kho hiện có");

        existing.Quantity = req.Quantity;
        await cart.SaveChangesAsync();
    }

    public async Task RemoveItemAsync(int buyerId, int listingId)
    {
        var deleted = await cart.DeleteItemAsync(buyerId, listingId);
        if (!deleted)
            throw new DomainException("cart.not_found", "Sản phẩm không có trong giỏ hàng");
    }
}
