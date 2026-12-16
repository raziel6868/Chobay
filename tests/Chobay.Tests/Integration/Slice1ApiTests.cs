using System.Net;
using System.Net.Http.Json;
using Chobay.Domain.Listings;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Tests.Integration;

/// <summary>LÁT 1 – Người 1. Hợp đồng API: xem README mục "API contract – Lát 1".</summary>
[Collection("api")]
public class Slice1ApiTests(ApiFactory api)
{
    private static object NewListingBody(int categoryId) => new
    {
        categoryId, title = "Bàn phím test", description = "Mô tả", condition = "New",
        price = 250_000m, quantity = 4, shippingFee = 15_000m,
    };

    private Task<int> CategoryId(string name) => api.Db(db => db.Categories.Where(c => c.Name == name).Select(c => c.Id).SingleAsync());
    private Task<int> ListingId(string titleStart) => api.Db(db => db.Listings.Where(l => l.Title.StartsWith(titleStart)).Select(l => l.Id).SingleAsync());

    [Fact]
    public async Task BR_CAT_01_unverified_seller_gets_403()
    {
        var client = await api.LoginAs("khoi.nguyenminh@gmail.com");
        var res = await client.PostAsJsonAsync("/api/listings", NewListingBody(await CategoryId("Máy tính")));

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("seller.not_verified", await HttpAssert.ProblemCode(res));
    }

    [Fact]
    public async Task BR_CAT_01_verified_seller_creates_draft_stored_with_flipped_stock()
    {
        var client = await api.LoginAs("techcorner.vn@gmail.com");
        var res = await client.PostAsJsonAsync("/api/listings", NewListingBody(await CategoryId("Máy tính")));

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await HttpAssert.Json(res)).GetProperty("id").GetInt32();
        var (status, raw, prices) = await api.Db(async db =>
        {
            var l = await db.Listings.Include(x => x.Prices).SingleAsync(x => x.Id == id);
            return (l.Status, l.Stock.Raw, l.Prices.Count);
        });
        Assert.Equal(ListingStatus.Draft, status);
        Assert.Equal(-5, raw);  // bản nháp còn 4 = ~4
        Assert.Equal(1, prices);
    }

    [Fact]
    public async Task BR_CAT_03_listing_detail_shows_current_and_previous_price()
    {
        var id = await ListingId("iPhone 13");
        var res = await api.Anonymous().GetAsync($"/api/listings/{id}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await HttpAssert.Json(res);
        Assert.Equal(8_490_000m, json.GetProperty("currentPrice").GetDecimal());
        Assert.Equal(8_990_000m, json.GetProperty("previousPrice").GetDecimal());
        Assert.True(json.GetProperty("isPurchasable").GetBoolean());
        Assert.Equal(2, json.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task BR_CAT_01_draft_listing_is_not_public()
    {
        var id = await ListingId("Sách giáo trình C#");
        Assert.Equal(HttpStatusCode.NotFound, (await api.Anonymous().GetAsync($"/api/listings/{id}")).StatusCode);
    }

    [Fact]
    public async Task BR_CAT_02_odata_lists_only_published_active_listings_with_count()
    {
        var sach = await CategoryId("Sách");
        var res = await api.Anonymous().GetAsync($"/odata/Listings?$filter=CategoryId eq {sach}&$count=true");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await HttpAssert.Json(res);
        Assert.Equal(3, json.GetProperty("@odata.count").GetInt32()); // 3 sách đang bán; bản nháp & tin đã kết thúc bị loại
    }

    [Fact]
    public async Task BR_CAT_02_odata_rejects_top_above_50()
        => Assert.Equal(HttpStatusCode.BadRequest, (await api.Anonymous().GetAsync("/odata/Listings?$top=1000")).StatusCode);
}
