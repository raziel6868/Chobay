using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record CheckoutRequest(int AddressId);

public record CheckoutOrderDto(int OrderId, int SellerId, decimal Total);

[ApiController]
[Authorize]
[Route("api/checkout")]
public class CheckoutController(ChobayDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<List<CheckoutOrderDto>>> Checkout(CheckoutRequest req)
    {
        var buyerId = User.GetUserId();
        var now = clock.GetUtcNow().UtcDateTime;

        var address = await db.Addresses
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == req.AddressId && a.UserId == buyerId);
        if (address is null) return NotFound();

        var cartItems = await db.CartItems
            .AsNoTracking()
            .Where(c => c.BuyerId == buyerId)
            .OrderBy(c => c.AddedAtUtc)
            .ToListAsync();

        if (cartItems.Count == 0)
            throw new DomainException("cart.empty", "Giỏ hàng trống");

        var listingIds = cartItems.Select(c => c.ListingId).ToList();
        var listings = await db.Listings
            .AsNoTracking()
            .Include(l => l.Prices)
            .Where(l => listingIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id);

        var lines = new List<CheckoutLine>();
        foreach (var item in cartItems)
        {
            if (!listings.TryGetValue(item.ListingId, out var listing))
                throw new DomainException("listing.not_found", "Một sản phẩm trong giỏ không còn tồn tại");

            if (listing.SellerId == buyerId)
                throw new DomainException("cart.own_listing", "Không thể đặt mua sản phẩm của chính mình");

            var price = PriceSchedule.CurrentPrice(listing.Prices, now)
                ?? throw new DomainException("price.invalid", "Sản phẩm chưa có giá hợp lệ");

            lines.Add(new CheckoutLine(
                listing.Id,
                listing.SellerId,
                listing.Title,
                price,
                item.Quantity,
                listing.ShippingFee));
        }

        // Tách giỏ hàng thành từng OrderDraft theo SellerId (combined shipping).
        var drafts = CheckoutCalculator.Split(lines);

        // Chạy toàn bộ quá trình giữ kho nguyên tử + tạo đơn + dọn giỏ trong MỘT transaction.
        await using var tx = await db.Database.BeginTransactionAsync();

        // Sắp xếp theo ListingId tăng dần để tránh deadlock khi nhiều người mua cùng lúc.
        foreach (var line in lines.OrderBy(l => l.ListingId))
        {
            // Bài giảng lật bit: tin tạm ngừng có Stock < 0, nên điều kiện Stock >= @q
            // kiểm tra ĐỒNG THỜI "đang bán" và "đủ số lượng" ngay trong một câu UPDATE nguyên tử.
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Listings
                SET Stock = Stock - {line.Quantity}
                WHERE Id = {line.ListingId}
                  AND Status = {(int)ListingStatus.Published}
                  AND Stock >= {line.Quantity}");

            if (affected == 0)
            {
                await tx.RollbackAsync();
                throw new DomainException("stock.insufficient", $"Sản phẩm '{line.Title}' không đủ hàng hoặc đã ngừng bán");
            }
        }

        var addressSnapshot = address.ToSnapshot();
        var orders = drafts
            .Select(d => Order.CreateFromDraft(buyerId, d, addressSnapshot, now))
            .ToList();

        db.Orders.AddRange(orders);
        await db.SaveChangesAsync();

        await db.CartItems
            .Where(c => c.BuyerId == buyerId)
            .ExecuteDeleteAsync();

        await tx.CommitAsync();

        var result = orders.Select(o => new CheckoutOrderDto(o.Id, o.SellerId, o.Total)).ToList();
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
