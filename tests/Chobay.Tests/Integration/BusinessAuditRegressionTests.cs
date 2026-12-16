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
}
