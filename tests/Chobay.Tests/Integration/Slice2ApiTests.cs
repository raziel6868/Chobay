using System.Net;
using System.Net.Http.Json;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Tests.Integration;

/// <summary>LÁT 2 – Người 2. Hợp đồng API: xem README mục "API contract – Lát 2".</summary>
[Collection("api")]
public class Slice2ApiTests(ApiFactory api)
{
    private Task<int> UserId(string email) => api.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
    private Task<int> ListingId(string titleStart) => api.Db(db => db.Listings.Where(l => l.Title.StartsWith(titleStart)).Select(l => l.Id).SingleAsync());
    private Task<int> DefaultAddressId(int userId) => api.Db(db => db.Addresses.Where(a => a.UserId == userId && a.IsDefault).Select(a => a.Id).SingleAsync());
    private Task<int> RawStock(int listingId) => api.Db(async db => (await db.Listings.Where(l => l.Id == listingId).Select(l => l.Stock).SingleAsync()).Raw);
    private Task ClearCart(int userId) => api.Db(db => db.CartItems.Where(c => c.BuyerId == userId).ExecuteDeleteAsync());

    private static async Task AddToCart(HttpClient client, int listingId, int quantity)
    {
        var res = await client.PostAsJsonAsync("/api/cart/items", new { listingId, quantity });
        Assert.True(res.IsSuccessStatusCode, $"Thêm vào giỏ thất bại: {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task BR_CHK_02_two_buyers_racing_for_the_last_item_only_one_wins()
    {
        // Chuẩn bị: một tin đang bán còn ĐÚNG 1 món.
        var sellerId = await UserId("techcorner.vn@gmail.com");
        var listingId = await api.Db(async db =>
        {
            var cat = await db.Categories.Select(c => c.Id).FirstAsync();
            var l = new Listing
            {
                SellerId = sellerId, CategoryId = cat, Title = "Món cuối cùng", Condition = ItemCondition.Used, ShippingFee = 10_000m,
                Status = ListingStatus.Published, Stock = StockLevel.FromRaw(1), CreatedAtUtc = DateTime.UtcNow,
                Prices = [new ListingPrice { EffectiveFromUtc = DateTime.UtcNow.AddDays(-1), Price = 500_000m }],
            };
            db.Listings.Add(l);
            await db.SaveChangesAsync();
            return l.Id;
        });
        var b1 = await UserId("an.nguyenvan98@gmail.com");
        var b2 = await UserId("binh.tranthi99@gmail.com");
        await ClearCart(b1);
        await ClearCart(b2);
        var c1 = await api.LoginAs("an.nguyenvan98@gmail.com");
        var c2 = await api.LoginAs("binh.tranthi99@gmail.com");
        await AddToCart(c1, listingId, 1);
        await AddToCart(c2, listingId, 1);
        var a1 = await DefaultAddressId(b1);
        var a2 = await DefaultAddressId(b2);

        // Hai người bấm "Đặt hàng" CÙNG LÚC.
        var results = await Task.WhenAll(
            c1.PostAsJsonAsync("/api/checkout", new { addressId = a1 }),
            c2.PostAsJsonAsync("/api/checkout", new { addressId = a2 }));

        var codes = results.Select(r => r.StatusCode).OrderBy(c => (int)c).ToArray();
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, codes);
        Assert.Equal(0, await RawStock(listingId));
        Assert.Equal(1, await api.Db(db => db.OrderItems.CountAsync(i => i.ListingId == listingId)));
    }

    [Fact]
    public async Task BR_CHK_02_cart_with_two_sellers_creates_two_orders_and_reserves_stock()
    {
        var b3 = await UserId("chau.leminh2001@gmail.com");
        await ClearCart(b3);
        var client = await api.LoginAs("chau.leminh2001@gmail.com");
        var cleanCode = await ListingId("Clean Code");   // seller3, 180.000, ship 20.000, còn 6
        var cable = await ListingId("Cáp sạc USB-C");    // seller2,  89.000, ship 15.000, còn 120
        await AddToCart(client, cleanCode, 2);
        await AddToCart(client, cable, 1);

        var res = await client.PostAsJsonAsync("/api/checkout", new { addressId = await DefaultAddressId(b3) });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var orders = (await HttpAssert.Json(res)).EnumerateArray().ToArray();
        Assert.Equal(2, orders.Length);
        var totals = orders.Select(o => o.GetProperty("total").GetDecimal()).OrderBy(t => t).ToArray();
        Assert.Equal(new[] { 104_000m, 380_000m }, totals); // 89.000+15.000 ; 180.000×2+20.000
        Assert.Equal(4, await RawStock(cleanCode));
        Assert.Equal(119, await RawStock(cable));
        Assert.Equal(0, await api.Db(db => db.CartItems.CountAsync(c => c.BuyerId == b3))); // giỏ được dọn sau khi đặt
    }

    [Fact]
    public async Task BR_PAY_01_paying_twice_with_same_idempotency_key_charges_once()
    {
        var b2 = await UserId("binh.tranthi99@gmail.com");
        await ClearCart(b2);
        var client = await api.LoginAs("binh.tranthi99@gmail.com");
        await AddToCart(client, await ListingId("Bàn phím cơ Keychron"), 1);
        var checkout = await HttpAssert.Json(await client.PostAsJsonAsync("/api/checkout", new { addressId = await DefaultAddressId(b2) }));
        var orderId = checkout[0].GetProperty("orderId").GetInt32();

        async Task<HttpResponseMessage> Pay(HttpClient c, string key)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/pay") { Content = JsonContent.Create(new { method = "ChobayPay" }) };
            req.Headers.Add("Idempotency-Key", key);
            return await c.SendAsync(req);
        }

        var first = await Pay(client, "key-abc-123");
        var second = await Pay(client, "key-abc-123");   // mạng lag, bấm lại

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal((await HttpAssert.Json(first)).GetProperty("paymentId").GetInt32(), (await HttpAssert.Json(second)).GetProperty("paymentId").GetInt32());
        Assert.Equal(1, await api.Db(db => db.Payments.CountAsync(p => p.OrderId == orderId)));
        Assert.Equal(OrderStatus.Paid, await api.Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));

        var third = await Pay(client, "key-khac");       // key khác nhưng đơn đã trả rồi
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("payment.order_not_payable", await HttpAssert.ProblemCode(third));

        var stranger = await api.LoginAs("an.nguyenvan98@gmail.com"); // trả tiền hộ đơn người khác → coi như không tồn tại
        Assert.Equal(HttpStatusCode.NotFound, (await Pay(stranger, "key-stranger")).StatusCode);
    }
}
