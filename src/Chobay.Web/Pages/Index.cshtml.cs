using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages;

public class IndexModel(ChobayApiClient api) : PageModel
{
    public List<ListingODataDto> FeaturedListings { get; set; } = [];
    public List<CategoryDto> Categories { get; set; } = [];
    public string? Error { get; set; }

    public async Task OnGetAsync()
    {
        var listingsTask = api.QueryListingsODataAsync("$top=8&$orderby=CreatedAtUtc desc");
        var categoriesTask = api.GetCategoriesAsync();

        await Task.WhenAll(listingsTask, categoriesTask);

        var res = await listingsTask;
        if (res.Ok && res.Data is not null)
        {
            FeaturedListings = res.Data.Value;
        }
        else
        {
            Error = res.Error;
        }

        var catRes = await categoriesTask;
        if (catRes.Ok && catRes.Data is not null)
        {
            Categories = catRes.Data;
        }
    }
}
