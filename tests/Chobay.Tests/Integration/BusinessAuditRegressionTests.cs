using System.Net;
using System.Net.Http.Json;
using Chobay.Domain.Admin;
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

    [Fact]
    public async Task Audit_seller_can_cancel_upcoming_scheduled_price_but_cannot_delete_active_or_past_price()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử huỷ lịch hẹn giá",
            description = "Mô tả",
            condition = "Used",
            price = 300_000m,
            quantity = 3,
            shippingFee = 15_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var id = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{id}/publish", null)).StatusCode);

        var futureUtc = DateTime.UtcNow.AddDays(2);
        var scheduleRes = await seller.PostAsJsonAsync($"/api/listings/{id}/prices", new
        {
            price = 250_000m,
            effectiveFromUtc = futureUtc,
        });
        Assert.Equal(HttpStatusCode.NoContent, scheduleRes.StatusCode);

        var initialUtc = await api.Db(db => db.ListingPrices
            .Where(p => p.ListingId == id)
            .OrderBy(p => p.EffectiveFromUtc)
            .Select(p => p.EffectiveFromUtc)
            .FirstAsync());
        var initialIso = DateTime.SpecifyKind(initialUtc, DateTimeKind.Utc).ToString("O");
        var futureIso = futureUtc.ToString("O");

        var deleteActiveRes = await seller.DeleteAsync($"/api/listings/{id}/prices?effectiveFromUtc={Uri.EscapeDataString(initialIso)}");
        Assert.Equal(HttpStatusCode.Conflict, deleteActiveRes.StatusCode);
        Assert.Equal("price.already_effective", await HttpAssert.ProblemCode(deleteActiveRes));

        var deleteFutureRes = await seller.DeleteAsync($"/api/listings/{id}/prices?effectiveFromUtc={Uri.EscapeDataString(futureIso)}");
        Assert.Equal(HttpStatusCode.NoContent, deleteFutureRes.StatusCode);

        var remainingPrices = await api.Db(db => db.ListingPrices
            .Where(p => p.ListingId == id)
            .Select(p => p.Price)
            .ToListAsync());
        Assert.Equal(new[] { 300_000m }, remainingPrices);

        var deleteAgainRes = await seller.DeleteAsync($"/api/listings/{id}/prices?effectiveFromUtc={Uri.EscapeDataString(futureIso)}");
        Assert.Equal(HttpStatusCode.NotFound, deleteAgainRes.StatusCode);
        Assert.Equal("price.not_found", await HttpAssert.ProblemCode(deleteAgainRes));

        var stranger = await api.LoginAs("docuhanoi.shop@gmail.com");
        var strangerRes = await stranger.DeleteAsync($"/api/listings/{id}/prices?effectiveFromUtc={Uri.EscapeDataString(initialIso)}");
        Assert.Equal(HttpStatusCode.NotFound, strangerRes.StatusCode);
    }

    [Fact]
    public async Task Audit_locking_seller_immediately_pauses_all_active_listings_blocking_purchase()
    {
        const string sellerEmail = "audit.locked.seller@gmail.com";
        var regRes = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = sellerEmail,
            password = "Password@123",
            displayName = "Seller Sẽ Bị Khoá",
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var sellerId = await UserId(sellerEmail);

        var listingId = await api.Db(async db =>
        {
            await db.Users.Where(u => u.Id == sellerId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsSellerVerified, true));

            var catId = await db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync();
            var l = new Listing
            {
                SellerId = sellerId,
                CategoryId = catId,
                Title = "Sản phẩm của seller sắp bị khoá",
                Description = "Mô tả",
                Condition = ItemCondition.Used,
                ShippingFee = 15_000m,
                Status = ListingStatus.Published,
                Stock = StockLevel.FromRaw(5),
                CreatedAtUtc = DateTime.UtcNow,
                Prices = [new ListingPrice { EffectiveFromUtc = DateTime.UtcNow.AddDays(-1), Price = 200_000m }],
            };
            db.Listings.Add(l);
            await db.SaveChangesAsync();
            return l.Id;
        });

        var odataBeforeRes = await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}");
        Assert.Equal(HttpStatusCode.OK, odataBeforeRes.StatusCode);
        Assert.Equal(1, (await HttpAssert.Json(odataBeforeRes)).GetProperty("value").GetArrayLength());

        var superAdmin = await api.LoginAs("admin.chobay@gmail.com");
        Assert.Equal(HttpStatusCode.NoContent, (await superAdmin.PostAsync($"/api/admin/users/{sellerId}/lock", null)).StatusCode);

        var rawAfterLock = await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync());
        Assert.Equal(-6, rawAfterLock);

        var odataAfterRes = await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}");
        Assert.Equal(HttpStatusCode.OK, odataAfterRes.StatusCode);
        Assert.Equal(0, (await HttpAssert.Json(odataAfterRes)).GetProperty("value").GetArrayLength());

        var buyer = await api.LoginAs("an.nguyenvan98@gmail.com");
        var cartRes = await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 });
        Assert.Equal(HttpStatusCode.Conflict, cartRes.StatusCode);
        Assert.Equal("stock.not_active", await HttpAssert.ProblemCode(cartRes));

        Assert.Equal(HttpStatusCode.NoContent, (await superAdmin.PostAsync($"/api/admin/users/{sellerId}/unlock", null)).StatusCode);
        var rawAfterUnlock = await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync());
        Assert.Equal(-6, rawAfterUnlock);
    }

    [Fact]
    public async Task Audit_moderator_without_manage_admins_cannot_lock_or_unlock_admin()
    {
        const string modEmail = "audit.moderator@gmail.com";
        var regRes = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = modEmail,
            password = "Password@123",
            displayName = "Moderator Kiểm Thử",
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        await api.Db(db => db.Users
            .Where(u => u.Email == modEmail)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.AdminPermissions, Permissions.Moderator)));

        var moderator = await api.LoginAs(modEmail, "Password@123");
        var superAdminId = await UserId("admin.chobay@gmail.com");

        var lockRes = await moderator.PostAsync($"/api/admin/users/{superAdminId}/lock", null);
        Assert.Equal(HttpStatusCode.Forbidden, lockRes.StatusCode);
        Assert.Equal("admin.manage_admins.forbidden", await HttpAssert.ProblemCode(lockRes));

        Assert.False(await api.Db(db => db.Users.Where(u => u.Id == superAdminId).Select(u => u.IsLocked).SingleAsync()));

        var unlockRes = await moderator.PostAsync($"/api/admin/users/{superAdminId}/unlock", null);
        Assert.Equal(HttpStatusCode.Forbidden, unlockRes.StatusCode);
        Assert.Equal("admin.manage_admins.forbidden", await HttpAssert.ProblemCode(unlockRes));
    }

    [Fact]
    public async Task Audit_checkout_rejects_stale_expected_total_when_price_changed()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử lệch giá khi checkout",
            description = "Mô tả",
            condition = "New",
            price = 400_000m,
            quantity = 5,
            shippingFee = 20_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        const string buyerEmail = "audit.drift.buyer@gmail.com";
        var regRes = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = buyerEmail,
            password = "Password@123",
            displayName = "Buyer Lệch Giá",
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var buyerId = await UserId(buyerEmail);
        var buyer = await api.LoginAs(buyerEmail, "Password@123");

        var addrRes = await buyer.PostAsJsonAsync("/api/addresses", new
        {
            fullName = "Buyer Lệch Giá",
            phone = "0901234567",
            line = "123 Lê Lợi",
            city = "Hà Nội",
            isDefault = true,
        });
        Assert.Equal(HttpStatusCode.Created, addrRes.StatusCode);
        var addressId = (await HttpAssert.Json(addrRes)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 })).StatusCode);

        // Người bán tăng giá ngay lập tức lên 500_000m sau khi người mua đã thêm vào giỏ.
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new { price = 500_000m })).StatusCode);

        var staleCheckoutRes = await buyer.PostAsJsonAsync("/api/checkout", new
        {
            addressId,
            expectedTotal = 420_000m,
        });
        Assert.Equal(HttpStatusCode.Conflict, staleCheckoutRes.StatusCode);
        Assert.Equal("checkout.price_changed", await HttpAssert.ProblemCode(staleCheckoutRes));

        Assert.Equal(5, await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync()));
        Assert.Equal(1, await api.Db(db => db.CartItems.CountAsync(c => c.BuyerId == buyerId && c.ListingId == listingId)));

        var freshCheckoutRes = await buyer.PostAsJsonAsync("/api/checkout", new
        {
            addressId,
            expectedTotal = 520_000m,
        });
        Assert.Equal(HttpStatusCode.Created, freshCheckoutRes.StatusCode);
        var createdOrder = (await HttpAssert.Json(freshCheckoutRes))[0];
        Assert.Equal(520_000m, createdOrder.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Audit_concurrent_cancel_on_paid_order_restocks_only_once()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử huỷ đồng thời đơn đã trả",
            description = "Mô tả",
            condition = "New",
            price = 300_000m,
            quantity = 5,
            shippingFee = 10_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        const string buyerEmail = "audit.cancel.buyer@gmail.com";
        var regRes = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = buyerEmail,
            password = "Password@123",
            displayName = "Buyer Huỷ Đồng Thời",
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var buyer = await api.LoginAs(buyerEmail, "Password@123");

        var addrRes = await buyer.PostAsJsonAsync("/api/addresses", new
        {
            fullName = "Buyer Huỷ Đồng Thời",
            phone = "0909876543",
            line = "456 Hai Bà Trưng",
            city = "Hà Nội",
            isDefault = true,
        });
        Assert.Equal(HttpStatusCode.Created, addrRes.StatusCode);
        var addressId = (await HttpAssert.Json(addrRes)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 2 })).StatusCode);

        var checkoutRes = await buyer.PostAsJsonAsync("/api/checkout", new { addressId });
        Assert.Equal(HttpStatusCode.Created, checkoutRes.StatusCode);
        var orderId = (await HttpAssert.Json(checkoutRes))[0].GetProperty("orderId").GetInt32();
        Assert.Equal(3, await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync()));

        var payReq = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/pay")
        {
            Content = JsonContent.Create(new { method = "ChobayPay" }),
        };
        payReq.Headers.Add("Idempotency-Key", "audit-concurrent-cancel-pay-1");
        Assert.Equal(HttpStatusCode.OK, (await buyer.SendAsync(payReq)).StatusCode);

        var supportAdmin = await api.LoginAs("cskh.chobay@gmail.com");
        var results = await Task.WhenAll(
            seller.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason = "Hết hàng" }),
            supportAdmin.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason = "Khiếu nại" }));

        var noContentCount = results.Count(r => r.StatusCode == HttpStatusCode.NoContent);
        var conflictRes = results.SingleOrDefault(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, noContentCount);
        Assert.NotNull(conflictRes);
        Assert.Equal("order.invalid_transition", await HttpAssert.ProblemCode(conflictRes!));

        var orderStatus = await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync());
        var finalStock = await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync());
        Assert.Equal(OrderStatus.Cancelled, orderStatus);
        Assert.Equal(5, finalStock);
    }

    [Fact]
    public async Task Audit_vietqr_confirm_transfer_enforces_rbac_exact_amount_and_blocks_duplicate_bank_ref()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử đối soát VietQR",
            description = "Mô tả",
            condition = "New",
            price = 250_000m,
            quantity = 4,
            shippingFee = 20_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        const string buyerEmail = "audit.vietqr.buyer@gmail.com";
        var regRes = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = buyerEmail,
            password = "Password@123",
            displayName = "Buyer VietQR",
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var buyer = await api.LoginAs(buyerEmail, "Password@123");

        var addrRes = await buyer.PostAsJsonAsync("/api/addresses", new
        {
            fullName = "Buyer VietQR",
            phone = "0901112233",
            line = "10 Lê Lợi",
            city = "TP. Hồ Chí Minh",
            isDefault = true,
        });
        Assert.Equal(HttpStatusCode.Created, addrRes.StatusCode);
        var addressId = (await HttpAssert.Json(addrRes)).GetProperty("id").GetInt32();

        async Task<int> CreatePendingOrder()
        {
            Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 })).StatusCode);
            var cRes = await buyer.PostAsJsonAsync("/api/checkout", new { addressId });
            Assert.Equal(HttpStatusCode.Created, cRes.StatusCode);
            return (await HttpAssert.Json(cRes))[0].GetProperty("orderId").GetInt32();
        }

        var orderId = await CreatePendingOrder();
        var secondOrderId = await CreatePendingOrder();

        var detailRes = await buyer.GetAsync($"/api/orders/{orderId}");
        Assert.Equal(HttpStatusCode.OK, detailRes.StatusCode);
        var detailJson = await HttpAssert.Json(detailRes);
        var vietQr = detailJson.GetProperty("vietQr");
        Assert.Equal($"CHOBAY DH{orderId}", vietQr.GetProperty("transferContent").GetString());
        Assert.Contains("img.vietqr.io", vietQr.GetProperty("qrImageUrl").GetString());

        // Buyer, Seller và Monitor (perm 9, không có ResolveDisputes) đều bị chặn 403.
        var monitor = await api.LoginAs("vanhanh.chobay@gmail.com");
        var validPayload = new { bankTransactionId = "FT26AUDIT001", receivedAmount = 270_000m };
        Assert.Equal(HttpStatusCode.Forbidden, (await buyer.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", validPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", validPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await monitor.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", validPayload)).StatusCode);

        var support = await api.LoginAs("cskh.chobay@gmail.com");
        var shortAmountRes = await support.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", new
        {
            bankTransactionId = "FT26AUDIT001",
            receivedAmount = 260_000m,
        });
        Assert.Equal(HttpStatusCode.BadRequest, shortAmountRes.StatusCode);
        Assert.Equal("payment.amount_mismatch", await HttpAssert.ProblemCode(shortAmountRes));
        Assert.Equal(OrderStatus.PendingPayment, await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));

        // Xác nhận đúng số tiền -> Paid, VietQR ẩn khỏi chi tiết đơn.
        var confirmRes = await support.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", validPayload);
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var payment = await api.Db(db => db.Payments.SingleAsync(p => p.OrderId == orderId));
        Assert.Equal(PaymentMethod.VietQr, payment.Method);
        Assert.Equal("FT26AUDIT001", payment.ProviderTxnId);
        Assert.Equal(OrderStatus.Paid, await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));

        var paidDetailJson = await HttpAssert.Json(await buyer.GetAsync($"/api/orders/{orderId}"));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, paidDetailJson.GetProperty("vietQr").ValueKind);

        // Bấm xác nhận lại cùng mã FT cho chính đơn đó -> 200 idempotent, không tạo payment thứ hai.
        var replayRes = await support.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", validPayload);
        Assert.Equal(HttpStatusCode.OK, replayRes.StatusCode);
        Assert.Equal(1, await api.Db(db => db.Payments.CountAsync(p => p.OrderId == orderId)));

        // Dùng lại đúng mã FT26AUDIT001 để xác nhận cho đơn thứ 2 -> bị chặn 409 payment.duplicate_key.
        var reuseRes = await support.PostAsJsonAsync($"/api/admin/orders/{secondOrderId}/confirm-transfer", validPayload);
        Assert.Equal(HttpStatusCode.Conflict, reuseRes.StatusCode);
        Assert.Equal("payment.duplicate_key", await HttpAssert.ProblemCode(reuseRes));
    }

    [Fact]
    public async Task Audit_vietqr_confirm_transfer_rejects_expired_order_and_restocks()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử đối soát VietQR quá hạn",
            description = "Mô tả",
            condition = "Used",
            price = 200_000m,
            quantity = 3,
            shippingFee = 15_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        var buyerEmail = "chau.leminh2001@gmail.com";
        var buyerId = await UserId(buyerEmail);
        await api.Db(db => db.CartItems.Where(c => c.BuyerId == buyerId).ExecuteDeleteAsync());
        var buyer = await api.LoginAs(buyerEmail);
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 })).StatusCode);

        var checkoutRes = await buyer.PostAsJsonAsync("/api/checkout", new { addressId = await DefaultAddressId(buyerId) });
        Assert.Equal(HttpStatusCode.Created, checkoutRes.StatusCode);
        var orderId = (await HttpAssert.Json(checkoutRes))[0].GetProperty("orderId").GetInt32();
        Assert.Equal(2, await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync()));

        var expiredAt = DateTime.UtcNow.AddMinutes(-16);
        await api.Db(db => db.Orders
            .Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAtUtc, expiredAt)));

        var support = await api.LoginAs("cskh.chobay@gmail.com");
        var res = await support.PostAsJsonAsync($"/api/admin/orders/{orderId}/confirm-transfer", new
        {
            bankTransactionId = "FT26EXPIRED999",
            receivedAmount = 215_000m,
        });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("payment.order_expired", await HttpAssert.ProblemCode(res));
        Assert.Equal(OrderStatus.Cancelled, await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));
        Assert.Equal(3, await api.Db(db => db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock.Raw).SingleAsync()));
    }

    [Fact]
    public async Task Audit_listing_image_upload_validates_magic_bytes_serves_file_and_enforces_published_min_one_image()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var stranger = await api.LoginAs("docuhanoi.shop@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử upload ảnh bảo mật",
            description = "Mô tả",
            condition = "New",
            price = 450_000m,
            quantity = 3,
            shippingFee = 15_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();

        // Tạo draft qua API không được tự gán ảnh hardcode theo CategoryId.
        var initialDetail = await HttpAssert.Json(await seller.GetAsync($"/api/listings/{listingId}"));
        Assert.Equal(0, initialDetail.GetProperty("images").GetArrayLength());

        var uploadedUrls = new List<string>();
        try
        {
            // 1. Giả mạo đuôi .jpg bằng nội dung HTML script -> phải bị chặn 400 image.invalid_type.
            using (var spoofForm = new MultipartFormDataContent())
            {
                spoofForm.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>")), "files", "evil.jpg");
                var spoofRes = await seller.PostAsync($"/api/listings/{listingId}/images", spoofForm);
                Assert.Equal(HttpStatusCode.BadRequest, spoofRes.StatusCode);
                Assert.Equal("image.invalid_type", await HttpAssert.ProblemCode(spoofRes));
            }

            // 2. Upload ảnh PNG hợp lệ (magic bytes 89 50 4E 47 0D 0A 1A 0A...).
            var validPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
            int img1Id;
            string img1Url;
            using (var pngForm = new MultipartFormDataContent())
            {
                pngForm.Add(new ByteArrayContent(validPng), "files", "photo1.png");
                var uploadRes = await seller.PostAsync($"/api/listings/{listingId}/images", pngForm);
                Assert.Equal(HttpStatusCode.OK, uploadRes.StatusCode);
                var arr = await HttpAssert.Json(uploadRes);
                Assert.Equal(1, arr.GetArrayLength());
                img1Id = arr[0].GetProperty("id").GetInt32();
                img1Url = arr[0].GetProperty("url").GetString()!;
                Assert.StartsWith("/uploads/listings/", img1Url);
                Assert.EndsWith(".png", img1Url);
                uploadedUrls.Add(img1Url);
            }

            // Phục vụ tệp ảnh qua controller kèm header X-Content-Type-Options: nosniff.
            var fileName1 = Path.GetFileName(img1Url);
            var serveRes = await api.Anonymous().GetAsync($"/api/uploads/listings/{fileName1}");
            Assert.Equal(HttpStatusCode.OK, serveRes.StatusCode);
            Assert.Equal("image/png", serveRes.Content.Headers.ContentType?.MediaType);
            Assert.True(serveRes.Headers.TryGetValues("X-Content-Type-Options", out var nosniff) && nosniff.Contains("nosniff"));

            // Chặn IDOR người lạ upload hoặc xoá ảnh.
            using (var strangerForm = new MultipartFormDataContent())
            {
                strangerForm.Add(new ByteArrayContent(validPng), "files", "hack.png");
                Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/listings/{listingId}/images", strangerForm)).StatusCode);
            }
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/listings/{listingId}/images/{img1Id}")).StatusCode);

            // 3. Sau khi Publish: không được xoá ảnh cuối cùng -> 409 listing.image_required.
            Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);
            var delSoleRes = await seller.DeleteAsync($"/api/listings/{listingId}/images/{img1Id}");
            Assert.Equal(HttpStatusCode.Conflict, delSoleRes.StatusCode);
            Assert.Equal("listing.image_required", await HttpAssert.ProblemCode(delSoleRes));

            // 4. Upload ảnh JPEG thứ 2 -> được phép xoá ảnh #1 và ảnh #2 tự sắp lại SortOrder = 0.
            var validJpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 };
            using (var jpgForm = new MultipartFormDataContent())
            {
                jpgForm.Add(new ByteArrayContent(validJpg), "files", "photo2.jpg");
                var upload2Res = await seller.PostAsync($"/api/listings/{listingId}/images", jpgForm);
                Assert.Equal(HttpStatusCode.OK, upload2Res.StatusCode);
                var arr2 = await HttpAssert.Json(upload2Res);
                Assert.Equal(2, arr2.GetArrayLength());
                uploadedUrls.Add(arr2[1].GetProperty("url").GetString()!);
            }

            Assert.Equal(HttpStatusCode.NoContent, (await seller.DeleteAsync($"/api/listings/{listingId}/images/{img1Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await api.Anonymous().GetAsync($"/api/uploads/listings/{fileName1}")).StatusCode);

            var afterDetail = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{listingId}"));
            Assert.Equal(1, afterDetail.GetProperty("images").GetArrayLength());
            Assert.Equal(0, afterDetail.GetProperty("images")[0].GetProperty("sortOrder").GetInt32());
        }
        finally
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "Chobay.slnx")))
                root = root.Parent;

            var imgDir = root is null ? null : Path.Combine(root.FullName, "src", "Chobay.Api", "Uploads", "listings");
            if (imgDir is not null && Directory.Exists(imgDir))
            {
                foreach (var url in uploadedUrls)
                {
                    var f = Path.Combine(imgDir, Path.GetFileName(url));
                    if (File.Exists(f)) File.Delete(f);
                }
            }
        }
    }

    [Fact]
    public async Task Audit_listing_image_upload_rejects_more_than_five_images_or_ended_listing()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Where(c => c.Name != "Sách").Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Tin kiểm thử giới hạn 5 ảnh và trạng thái Ended",
            description = "Mô tả",
            condition = "Used",
            price = 250_000m,
            quantity = 2,
            shippingFee = 10_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();

        var validJpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        using (var sixForm = new MultipartFormDataContent())
        {
            for (var i = 1; i <= 6; i++)
                sixForm.Add(new ByteArrayContent(validJpg), "files", $"p{i}.jpg");
            var res6 = await seller.PostAsync($"/api/listings/{listingId}/images", sixForm);
            Assert.Equal(HttpStatusCode.BadRequest, res6.StatusCode);
            Assert.Equal("listing.too_many_images", await HttpAssert.ProblemCode(res6));
        }

        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/end", null)).StatusCode);
        using (var endedForm = new MultipartFormDataContent())
        {
            endedForm.Add(new ByteArrayContent(validJpg), "files", "p1.jpg");
            var endedRes = await seller.PostAsync($"/api/listings/{listingId}/images", endedForm);
            Assert.Equal(HttpStatusCode.Conflict, endedRes.StatusCode);
            Assert.Equal("listing.invalid_transition", await HttpAssert.ProblemCode(endedRes));
        }
    }

    [Fact]
    public async Task Audit_partial_cart_checkout_recalculates_combined_shipping_for_selected_subset_and_preserves_unselected_items()
    {
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());
        var sellerA = await api.LoginAs("techcorner.vn@gmail.com");
        var sellerB = await api.LoginAs("docuhanoi.shop@gmail.com");

        async Task<int> CreateAndPublish(HttpClient client, string title, decimal price, decimal ship)
        {
            var res = await client.PostAsJsonAsync("/api/listings", new
            {
                categoryId = catId,
                title,
                description = "Mô tả test",
                condition = "New",
                price,
                quantity = 5,
                shippingFee = ship,
            });
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            var id = (await HttpAssert.Json(res)).GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/listings/{id}/publish", null)).StatusCode);
            return id;
        }

        var itemAHighShipId = await CreateAndPublish(sellerA, "Audit Ship Cao Seller A", 100_000m, 30_000m);
        var itemALowShipId  = await CreateAndPublish(sellerA, "Audit Ship Thấp Seller A", 80_000m, 15_000m);
        var itemBOtherId    = await CreateAndPublish(sellerB, "Audit Món Seller B", 50_000m, 25_000m);

        const string buyerEmail = "audit.partial.cart@gmail.com";
        Assert.Equal(HttpStatusCode.Created, (await api.Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = buyerEmail,
            password = "Password@123",
            displayName = "Buyer Chọn Món Giỏ Hàng",
        })).StatusCode);

        var buyer = await api.LoginAs(buyerEmail, "Password@123");
        var addrRes = await buyer.PostAsJsonAsync("/api/addresses", new
        {
            fullName = "Buyer Chọn Món",
            phone = "0905556677",
            line = "12 Nguyễn Trãi",
            city = "Hà Nội",
            isDefault = true,
        });
        Assert.Equal(HttpStatusCode.Created, addrRes.StatusCode);
        var addressId = (await HttpAssert.Json(addrRes)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId = itemAHighShipId, quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId = itemALowShipId, quantity = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId = itemBOtherId, quantity = 1 })).StatusCode);

        // Chỉ tick chọn đúng 1 món có ship 15,000 đ (x2) -> tổng 175,000 đ, không còn tính ship gộp 30,000 đ của món bị bỏ chọn.
        var checkoutRes = await buyer.PostAsJsonAsync("/api/checkout", new
        {
            addressId,
            listingIds = new[] { itemALowShipId },
            expectedTotal = 175_000m,
        });
        Assert.Equal(HttpStatusCode.Created, checkoutRes.StatusCode);
        var created = (await HttpAssert.Json(checkoutRes)).EnumerateArray().ToArray();
        Assert.Single(created);
        var createdOrderId = created[0].GetProperty("orderId").GetInt32();
        Assert.Equal(175_000m, created[0].GetProperty("total").GetDecimal());

        var orderShippingFee = await api.Db(db => db.Orders.Where(o => o.Id == createdOrderId).Select(o => o.ShippingFee).SingleAsync());
        Assert.Equal(15_000m, orderShippingFee);

        // Hai món không chọn vẫn còn nguyên trong giỏ hàng.
        var buyerId = await UserId(buyerEmail);
        var remainingIds = await api.Db(db => db.CartItems
            .Where(c => c.BuyerId == buyerId)
            .OrderBy(c => c.ListingId)
            .Select(c => c.ListingId)
            .ToListAsync());
        Assert.Equal(new[] { itemAHighShipId, itemBOtherId }.OrderBy(x => x).ToArray(), remainingIds.ToArray());
    }

    [Fact]
    public async Task Audit_partial_cart_checkout_rejects_missing_selected_listing_id()
    {
        var buyer = await api.LoginAs("an.nguyenvan98@gmail.com");
        var buyerId = await UserId("an.nguyenvan98@gmail.com");
        var listingId = await ListingId("Clean Code");

        await api.Db(db => db.CartItems.Where(c => c.BuyerId == buyerId).ExecuteDeleteAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsJsonAsync("/api/cart/items", new { listingId, quantity = 1 })).StatusCode);

        var ordersBefore = await api.Db(db => db.Orders.CountAsync(o => o.BuyerId == buyerId));
        var res = await buyer.PostAsJsonAsync("/api/checkout", new
        {
            addressId = await DefaultAddressId(buyerId),
            listingIds = new[] { listingId, 999_999 },
        });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("cart.items_changed", await HttpAssert.ProblemCode(res));
        Assert.Equal(ordersBefore, await api.Db(db => db.Orders.CountAsync(o => o.BuyerId == buyerId)));
        Assert.Equal(1, await api.Db(db => db.CartItems.CountAsync(c => c.BuyerId == buyerId && c.ListingId == listingId)));
    }

    [Fact]
    public async Task Audit_price_change_rejects_unchanged_price_too_far_future_and_more_than_five_scheduled_prices()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Audit Quy Tắc Đổi Giá & Lịch Hẹn",
            description = "Mô tả",
            condition = "New",
            price = 1_000_000m,
            quantity = 3,
            shippingFee = 15_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        // 1. Không cho đổi sang đúng giá hiện hành (trùng giá liền trước).
        var unchangedRes = await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new
        {
            price = 1_000_000m,
        });
        Assert.Equal(HttpStatusCode.BadRequest, unchangedRes.StatusCode);
        Assert.Equal("price.unchanged", await HttpAssert.ProblemCode(unchangedRes));

        // 2. Không cho hẹn quá 90 ngày.
        var farRes = await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new
        {
            price = 900_000m,
            effectiveFromUtc = DateTime.UtcNow.AddDays(95),
        });
        Assert.Equal(HttpStatusCode.BadRequest, farRes.StatusCode);
        Assert.Equal("price.too_far_future", await HttpAssert.ProblemCode(farRes));

        // 3. Tối đa 5 lịch hẹn tương lai; mốc thứ 6 bị từ chối.
        var scheduleTimes = new List<DateTime>();
        for (var i = 1; i <= 5; i++)
        {
            var t = DateTime.UtcNow.AddDays(i);
            scheduleTimes.Add(t);
            var okRes = await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new
            {
                price = 1_000_000m - i * 20_000m,
                effectiveFromUtc = t,
            });
            Assert.Equal(HttpStatusCode.NoContent, okRes.StatusCode);
        }

        var sixthRes = await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new
        {
            price = 800_000m,
            effectiveFromUtc = DateTime.UtcNow.AddDays(10),
        });
        Assert.Equal(HttpStatusCode.BadRequest, sixthRes.StatusCode);
        Assert.Equal("price.too_many_scheduled", await HttpAssert.ProblemCode(sixthRes));

        // Huỷ bớt 1 lịch hẹn rồi hẹn quay lại giá ban đầu sau các mốc giảm giá vẫn hợp lệ (vì giá liền trước ở ngày +10 là 920k != 1M).
        var delRes = await seller.DeleteAsync($"/api/listings/{listingId}/prices?effectiveFromUtc={Uri.EscapeDataString(scheduleTimes[^1].ToString("O"))}");
        Assert.Equal(HttpStatusCode.NoContent, delRes.StatusCode);

        var restoreScheduleRes = await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new
        {
            price = 1_000_000m,
            effectiveFromUtc = DateTime.UtcNow.AddDays(10),
        });
        Assert.Equal(HttpStatusCode.NoContent, restoreScheduleRes.StatusCode);
    }

    [Fact]
    public async Task Audit_fake_discount_inflate_then_drop_suppresses_discount_reference_price_across_detail_and_odata()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Audit Chống Nâng Giá Ảo EU Omnibus",
            description = "Mô tả",
            condition = "Used",
            price = 1_000_000m,
            quantity = 4,
            shippingFee = 20_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        // Bơm giá lên 5,000,000 rồi hạ lại đúng 1,000,000 để giả lập chiêu trò treo -80% ảo.
        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new { price = 5_000_000m })).StatusCode);
        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new { price = 1_000_000m })).StatusCode);

        var detailFake = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{listingId}"));
        Assert.Equal(1_000_000m, detailFake.GetProperty("currentPrice").GetDecimal());
        Assert.Equal(5_000_000m, detailFake.GetProperty("previousPrice").GetDecimal());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, detailFake.GetProperty("discountReferencePrice").ValueKind);

        var odataFake = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}"));
        var odataFakeItem = odataFake.GetProperty("value")[0];
        Assert.Equal(5_000_000m, odataFakeItem.GetProperty("PreviousPrice").GetDecimal());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, odataFakeItem.GetProperty("DiscountReferencePrice").ValueKind);

        // Giảm thật xuống 850,000 đ (-15% so với đáy 30 ngày là 1,000,000 đ, KHÔNG tính từ giá ảo 5,000,000 đ).
        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new { price = 850_000m })).StatusCode);

        var detailReal = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{listingId}"));
        Assert.Equal(850_000m, detailReal.GetProperty("currentPrice").GetDecimal());
        Assert.Equal(1_000_000m, detailReal.GetProperty("discountReferencePrice").GetDecimal());

        var odataReal = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}"));
        Assert.Equal(1_000_000m, odataReal.GetProperty("value")[0].GetProperty("DiscountReferencePrice").GetDecimal());
    }

    [Fact]
    public async Task Audit_trivial_discount_below_five_percent_has_no_discount_reference_price()
    {
        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());

        async Task<int> CreatePublished(string title, decimal initialPrice)
        {
            var res = await seller.PostAsJsonAsync("/api/listings", new
            {
                categoryId = catId,
                title,
                description = "Mô tả",
                condition = "New",
                price = initialPrice,
                quantity = 2,
                shippingFee = 10_000m,
            });
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            var id = (await HttpAssert.Json(res)).GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{id}/publish", null)).StatusCode);
            return id;
        }

        // Giảm 3% (1,000,000 -> 970,000): chưa đạt ngưỡng 5% → không hiện giá gạch ngang tham chiếu.
        var id3Pct = await CreatePublished("Audit Giảm Dưới 5%", 1_000_000m);
        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{id3Pct}/prices", new { price = 970_000m })).StatusCode);

        var detail3 = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{id3Pct}"));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, detail3.GetProperty("discountReferencePrice").ValueKind);

        var odata3 = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {id3Pct}"));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, odata3.GetProperty("value")[0].GetProperty("DiscountReferencePrice").ValueKind);

        // Giảm đúng 5% (1,000,000 -> 950,000): đạt ngưỡng 5% → trả về DiscountReferencePrice = 1,000,000.
        var id5Pct = await CreatePublished("Audit Giảm Đúng 5%", 1_000_000m);
        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{id5Pct}/prices", new { price = 950_000m })).StatusCode);

        var detail5 = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{id5Pct}"));
        Assert.Equal(1_000_000m, detail5.GetProperty("discountReferencePrice").GetDecimal());

        var odata5 = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {id5Pct}"));
        Assert.Equal(1_000_000m, odata5.GetProperty("value")[0].GetProperty("DiscountReferencePrice").GetDecimal());
    }

    [Fact]
    public async Task Audit_discount_badge_caps_at_99_percent_and_expires_after_30_days_perpetual_sale()
    {
        Assert.Equal(99, PriceSchedule.DiscountPercent(1_000m, 260_000m));

        var seller = await api.LoginAs("techcorner.vn@gmail.com");
        var catId = await api.Db(db => db.Categories.Select(c => c.Id).FirstAsync());

        var createRes = await seller.PostAsJsonAsync("/api/listings", new
        {
            categoryId = catId,
            title = "Audit Chống Perpetual Sale Sau 30 Ngày",
            description = "Mô tả",
            condition = "New",
            price = 260_000m,
            quantity = 3,
            shippingFee = 20_000m,
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var listingId = (await HttpAssert.Json(createRes)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/listings/{listingId}/publish", null)).StatusCode);

        await Task.Delay(25);
        Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsJsonAsync($"/api/listings/{listingId}/prices", new { price = 1_000m })).StatusCode);

        // Giả lập giá gốc 260k từ -45 ngày và mức giảm 1k đã kéo dài 31 ngày (> 30 ngày → tự tắt badge).
        var now = DateTime.UtcNow;
        await api.Db(async db =>
        {
            await db.ListingPrices
                .Where(p => p.ListingId == listingId && p.Price == 260_000m)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.EffectiveFromUtc, now.AddDays(-45)));
            await db.ListingPrices
                .Where(p => p.ListingId == listingId && p.Price == 1_000m)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.EffectiveFromUtc, now.AddDays(-31)));
        });

        var expiredDetail = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{listingId}"));
        Assert.Equal(1_000m, expiredDetail.GetProperty("currentPrice").GetDecimal());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, expiredDetail.GetProperty("discountReferencePrice").ValueKind);

        var expiredOData = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}"));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, expiredOData.GetProperty("value")[0].GetProperty("DiscountReferencePrice").ValueKind);

        // Khi mức giảm nằm trong vòng 30 ngày (-10 ngày), cả Detail và OData vẫn trả giá tham chiếu 260,000 đ (badge -99%).
        await api.Db(db => db.ListingPrices
            .Where(p => p.ListingId == listingId && p.Price == 1_000m)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.EffectiveFromUtc, now.AddDays(-10))));

        var activeDetail = await HttpAssert.Json(await api.Anonymous().GetAsync($"/api/listings/{listingId}"));
        Assert.Equal(260_000m, activeDetail.GetProperty("discountReferencePrice").GetDecimal());

        var activeOData = await HttpAssert.Json(await api.Anonymous().GetAsync($"/odata/Listings?$filter=Id eq {listingId}"));
        Assert.Equal(260_000m, activeOData.GetProperty("value")[0].GetProperty("DiscountReferencePrice").GetDecimal());
    }
}
