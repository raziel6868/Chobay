using System.Net;
using System.Net.Http.Json;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Tests.Integration;

/// <summary>
/// Kiểm thử hồi quy khoá các bất biến quan trọng phát hiện khi audit nghiệp vụ E2E.
/// </summary>
[Collection("api")]
public class BusinessAuditRegressionTests(ApiFactory api)
{
    private Task<int> UserId(string email)
        => api.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private Task<int> ListingId(string titleStart)
        => api.Db(db => db.Listings.Where(l => l.Title.StartsWith(titleStart)).Select(l => l.Id).SingleAsync());

    private Task<int> DefaultAddressId(int userId)
        => api.Db(db => db.Addresses.Where(a => a.UserId == userId && a.IsDefault).Select(a => a.Id).SingleAsync());

    [Fact]
    public async Task Audit_admin_hidden_listing_cannot_be_resumed_by_seller()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin vi phạm kiểm thử moderation",
            description = "Nội dung test",
            condition = "Used",
            price = 500_000m,
            quantity = 3,
            shippingFee = 20_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var id = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{id}/publish", null)).StatusCode);

        var admin = await api.LoginAs("admin.chobay@gmail.com");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/listings/{id}/hide", null)).StatusCode);

        var resumeRes = await seller.PostAsync($"/api/listings/{id}/resume", null);
        Assert.Equal(HttpStatusCode.Conflict, resumeRes.StatusCode);
        Assert.Equal("listing.invalid_transition", await HttpAssert.ProblemCode(resumeRes));

        var (status, raw) = await api.Db(async db =>
        {
            var l = await db.Listings.SingleAsync(x => x.Id == id);
            return (l.Status, l.Stock.Raw);
        });
        Assert.Equal(ListingStatus.Ended, status);
        Assert.True(raw < 0);
    }

    [Fact]
    public async Task Audit_expired_pending_order_cannot_be_paid_and_auto_cancels_with_restock()
    {
        var buyerEmail = "chau.leminh2001@gmail.com";
        var buyerId = await UserId(buyerEmail);
        await api.Db(db => db.CartItems.Where(c => c.BuyerId == buyerId).ExecuteDeleteAsync());

        var buyer = await api.LoginAs(buyerEmail);
        var listingId = await ListingId("Bàn phím cơ Keychron");
        var stockBefore = await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 })).StatusCode);
        var checkoutRes = await buyer.PostAsJsonAsync("/api/checkout", new { addressId = await DefaultAddressId(buyerId) });
        Assert.Equal(HttpStatusCode.Created, checkoutRes.StatusCode);
        var orderId = (await HttpAssert.Json(checkoutRes))[0].GetProperty("orderId").GetInt32();

        // Lùi CreatedAtUtc về 16 phút trước để giả lập đơn vừa quá hạn 15 phút trước khi BackgroundService chạy.
        var expiredTime = DateTime.UtcNow.AddMinutes(-16);
        await api.Db(db => db.Orders
            .Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAtUtc, expiredTime)));

        var payReq = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/pay")
        {
            Content = JsonContent.Create(new { method = "ChobayPay" }),
        };
        payReq.Headers.Add("Idempotency-Key", "audit-expired-pay-1");
        var payRes = await buyer.SendAsync(payReq);

        Assert.Equal(HttpStatusCode.Conflict, payRes.StatusCode);
        Assert.Equal("payment.order_expired", await HttpAssert.ProblemCode(payRes));

        var orderStatus = await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync());
        var stockAfter = await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync());
        Assert.Equal(OrderStatus.Cancelled, orderStatus);
        Assert.Equal(stockBefore, stockAfter);
    }

    [Fact]
    public async Task Audit_selective_buy_now_checkout_preserves_other_cart_items()
    {
        var buyerEmail = "binh.tranthi99@gmail.com";
        var buyerId = await UserId(buyerEmail);
        await api.Db(db => db.CartItems.Where(c => c.BuyerId == buyerId).ExecuteDeleteAsync());

        var buyer = await api.LoginAs(buyerEmail);
        var buyNowItemId = await ListingId("iPhone 13");
        var keepInCartId = await ListingId("Clean Code");
        var keepStockBefore = await api.Db(db => db.Listings.Where(l => l.Id == keepInCartId).Select(l => l.Stock.Raw).SingleAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId = keepInCartId, quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId = buyNowItemId, quantity = 1 })).StatusCode);

        var checkoutRes = await buyer.PostAsJsonAsync("/api/checkout", new
        {
            addressId = await DefaultAddressId(buyerId),
            listingIds = new[] { buyNowItemId },
        });
        Assert.Equal(HttpStatusCode.Created, checkoutRes.StatusCode);
        var createdOrders = (await HttpAssert.Json(checkoutRes)).EnumerateArray().ToArray();
        Assert.Single(createdOrders);

        var remainingCartListingIds = await api.Db(db => db.CartItems
            .Where(c => c.BuyerId == buyerId)
            .Select(c => c.ListingId)
            .ToListAsync());
        Assert.Equal(new[] { keepInCartId }, remainingCartListingIds);
        Assert.Equal(keepStockBefore, await api.Db(db => db.Listings.Where(l => l.Id == keepInCartId).Select(l => l.Stock.Raw).SingleAsync()));
    }

    [Fact]
    public async Task Audit_locked_user_active_jwt_is_blocked_immediately()
    {
        await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = "audit.locked.session@gmail.com",
            password = "Password@123",
            displayName = "Kiểm thử khoá phiên",
        });

        var userClient = await api.LoginAs("audit.locked.session@gmail.com", "Password@123");
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/orders")).StatusCode);

        var userId = await UserId("audit.locked.session@gmail.com");
        var admin = await api.LoginAs("admin.chobay@gmail.com");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{userId}/lock", null)).StatusCode);

        // Dùng lại đúng JWT cũ (chưa hết hạn) — phải bị chặn 403 auth.locked ngay lập tức.
        var blockedRes = await userClient.GetAsync("/api/orders");
        Assert.Equal(HttpStatusCode.Forbidden, blockedRes.StatusCode);
        Assert.Equal("auth.locked", await HttpAssert.ProblemCode(blockedRes));
    }
}
