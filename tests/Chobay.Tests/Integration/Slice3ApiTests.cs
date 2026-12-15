using System.Net;
using System.Net.Http.Json;
using Chobay.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Tests.Integration;

/// <summary>LÁT 3 – Người 3. Hợp đồng API: xem README mục "API contract – Lát 3".</summary>
[Collection("api")]
public class Slice3ApiTests(ApiFactory api)
{
    private Task<int> UserId(string email) => api.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private async Task<int> SeedOrder(string buyerEmail, OrderStatus status)
    {
        var buyer = await UserId(buyerEmail);
        return await api.Db(db => db.Orders.Where(o => o.BuyerId == buyer && o.Status == status).Select(o => o.Id).FirstAsync());
    }

    [Fact]
    public async Task BR_ORD_03_idor_only_parties_and_order_viewers_can_see_an_order()
    {
        var orderId = await SeedOrder("buyer1@chobay.local", OrderStatus.Completed); // buyer1 mua của seller3
        var url = $"/api/orders/{orderId}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await api.LoginAs("buyer1@chobay.local")).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await api.LoginAs("seller3@chobay.local")).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await api.LoginAs("monitor@chobay.local")).GetAsync(url)).StatusCode);  // 9 có ViewAllOrders
        Assert.Equal(HttpStatusCode.OK, (await (await api.LoginAs("support@chobay.local")).GetAsync(url)).StatusCode);  // 25 có ViewAllOrders
        // Người lạ nhận 404 (không phải 403) để không lộ việc đơn đó có tồn tại.
        Assert.Equal(HttpStatusCode.NotFound, (await (await api.LoginAs("buyer2@chobay.local")).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await api.LoginAs("seller2@chobay.local")).GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task BR_ADM_01_locking_users_requires_manage_users_bit()
    {
        var reg = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "lockme@chobay.local", password = "MatKhau@1", displayName = "Sẽ bị khoá" });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var targetId = await UserId("lockme@chobay.local");
        var url = $"/api/admin/users/{targetId}/lock";

        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.LoginAs("buyer1@chobay.local")).PostAsync(url, null)).StatusCode);  // perm 0
        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.LoginAs("monitor@chobay.local")).PostAsync(url, null)).StatusCode); // 9 thiếu bit 4
        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.LoginAs("support@chobay.local")).PostAsync(url, null)).StatusCode); // 25 thiếu bit 4
        Assert.Equal(HttpStatusCode.NoContent, (await (await api.LoginAs("superadmin@chobay.local")).PostAsync(url, null)).StatusCode);

        var login = await api.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = "lockme@chobay.local", password = "MatKhau@1" });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("auth.locked", await HttpAssert.ProblemCode(login));
    }

    [Fact]
    public async Task BR_ORD_03_only_the_orders_seller_can_ship_it()
    {
        var orderId = await SeedOrder("buyer3@chobay.local", OrderStatus.Paid); // buyer3 mua nồi cơm của seller1
        var body = new { carrier = "GHN", trackingNumber = "GHN999" };

        var other = await api.LoginAs("seller2@chobay.local");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/orders/{orderId}/ship", body)).StatusCode);

        var owner = await api.LoginAs("seller1@chobay.local");
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/orders/{orderId}/ship", body)).StatusCode);

        var (status, tracking) = await api.Db(async db =>
        {
            var o = await db.Orders.SingleAsync(x => x.Id == orderId);
            return (o.Status, o.TrackingNumber);
        });
        Assert.Equal(OrderStatus.Shipped, status);
        Assert.Equal("GHN999", tracking);
    }

    [Fact]
    public async Task BR_TRU_01_feedback_can_be_left_only_once_per_order_per_direction()
    {
        var orderId = await SeedOrder("buyer1@chobay.local", OrderStatus.Delivered); // buyer1 mua bàn phím của seller2
        var client = await api.LoginAs("buyer1@chobay.local");
        var body = new { rating = "Positive", comment = "Hàng tốt, giao nhanh" };

        var first = await client.PostAsJsonAsync($"/api/orders/{orderId}/feedback", body);
        var second = await client.PostAsJsonAsync($"/api/orders/{orderId}/feedback", body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("feedback.duplicate", await HttpAssert.ProblemCode(second));
        Assert.Equal(1, await api.Db(db => db.Feedbacks.CountAsync(f => f.OrderId == orderId)));
    }

    [Fact]
    public async Task BR_TRU_01_seller_feedback_summary_from_seed()
    {
        var seller3 = await UserId("seller3@chobay.local"); // seed: 1 Positive
        var res = await api.Anonymous().GetAsync($"/api/sellers/{seller3}/feedback-summary");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await HttpAssert.Json(res);
        Assert.Equal(1, json.GetProperty("score").GetInt32());
        Assert.Equal(100.0m, json.GetProperty("positivePercent").GetDecimal());
    }
}
