using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;

namespace Chobay.Api.Services;

public interface ICheckoutService
{
    Task<List<CheckoutOrderDto>> CheckoutAsync(int buyerId, CheckoutRequest req);
}

public class CheckoutService(
    IAddressRepository addresses,
    ICartRepository cart,
    IListingRepository listings,
    IOrderRepository orders,
    TimeProvider clock) : ICheckoutService
{
    public async Task<List<CheckoutOrderDto>> CheckoutAsync(int buyerId, CheckoutRequest req)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        var address = await addresses.FindOwnedAsync(req.AddressId, buyerId);
        if (address is null)
            throw new DomainException("address.not_found", "Địa chỉ giao hàng không tồn tại");

        var cartItems = await cart.GetByBuyerAsync(buyerId);
        if (cartItems.Count == 0)
            throw new DomainException("cart.empty", "Giỏ hàng trống");

        HashSet<int>? selectedIds = null;
        if (req.ListingIds is { Count: > 0 })
        {
            selectedIds = req.ListingIds.ToHashSet();
            cartItems = cartItems.Where(c => selectedIds.Contains(c.ListingId)).ToList();
            if (cartItems.Count == 0)
                throw new DomainException("cart.empty", "Không tìm thấy sản phẩm đã chọn trong giỏ hàng");
            if (cartItems.Count != selectedIds.Count)
                throw new DomainException("cart.items_changed", "Một số sản phẩm bạn chọn không còn trong giỏ hàng. Vui lòng kiểm tra lại.");
        }

        var listingList = await listings.GetByIdsWithDetailsAsync(cartItems.Select(c => c.ListingId));
        var listingMap = listingList.ToDictionary(l => l.Id);

        var lines = new List<CheckoutLine>();
        foreach (var item in cartItems)
        {
            if (!listingMap.TryGetValue(item.ListingId, out var listing))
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

        // Nếu client gửi ExpectedTotal (tổng tiền hiển thị trước khi bấm đặt) mà giá/ship vừa đổi → báo 409 để xác nhận lại.
        var actualTotal = drafts.Sum(d => d.Total);
        if (req.ExpectedTotal.HasValue && req.ExpectedTotal.Value != actualTotal)
        {
            throw new DomainException(
                "checkout.price_changed",
                $"Giá sản phẩm hoặc phí vận chuyển vừa thay đổi (tổng mới: {actualTotal:N0} đ). Vui lòng kiểm tra lại giỏ hàng trước khi đặt.");
        }

        // Chạy toàn bộ quá trình giữ kho nguyên tử + tạo đơn + dọn giỏ trong MỘT transaction.
        await using var tx = await orders.BeginTransactionAsync();

        // Sắp xếp theo ListingId tăng dần để tránh deadlock khi nhiều người mua cùng lúc.
        foreach (var line in lines.OrderBy(l => l.ListingId))
        {
            var reserved = await listings.TryReserveStockAtomicAsync(line.ListingId, line.Quantity);
            if (!reserved)
            {
                await tx.RollbackAsync();
                throw new DomainException("stock.insufficient", $"Sản phẩm '{line.Title}' không đủ hàng hoặc đã ngừng bán");
            }
        }

        var addressSnapshot = address.ToSnapshot();
        var createdOrders = drafts
            .Select(d => Order.CreateFromDraft(buyerId, d, addressSnapshot, now))
            .ToList();

        await orders.AddRangeAsync(createdOrders);
        await orders.SaveChangesAsync();

        if (selectedIds is not null)
            await cart.RemoveItemsAsync(buyerId, selectedIds);
        else
            await cart.ClearBuyerCartAsync(buyerId);

        await tx.CommitAsync();

        return createdOrders.Select(o => new CheckoutOrderDto(o.Id, o.SellerId, o.Total)).ToList();
    }
}
