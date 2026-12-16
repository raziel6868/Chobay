using System.Globalization;
using Chobay.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chobay.Web.Pages.Listings;

public class IndexModel(ChobayApiClient api) : PageModel
{
    public const int PageSize = 12;

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Condition { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MinPrice { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MaxPrice { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "newest";
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;

    public List<CategoryDto> Categories { get; set; } = [];
    public List<ListingODataDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
    public string? Error { get; set; }

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Q)
        || CategoryId.HasValue
        || !string.IsNullOrWhiteSpace(Condition)
        || MinPrice.HasValue
        || MaxPrice.HasValue
        || Sort != "newest";

    public async Task OnGetAsync()
    {
        if (PageNumber < 1) PageNumber = 1;

        var catRes = await api.GetCategoriesAsync();
        if (catRes.Ok && catRes.Data is not null)
            Categories = catRes.Data;

        if (MinPrice.HasValue && MaxPrice.HasValue && MinPrice > MaxPrice)
        {
            Error = "Giá tối thiểu không được lớn hơn giá tối đa.";
            return;
        }

        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var safe = Q.Trim().Replace("'", "''");
            filters.Add($"contains(Title,'{safe}')");
        }
        if (CategoryId is not null)
            filters.Add($"CategoryId eq {CategoryId.Value}");
        if (!string.IsNullOrWhiteSpace(Condition))
        {
            var safeCond = Condition.Trim().Replace("'", "''");
            filters.Add($"Condition eq '{safeCond}'");
        }
        if (MinPrice is not null)
            filters.Add($"CurrentPrice ge {MinPrice.Value.ToString(CultureInfo.InvariantCulture)}");
        if (MaxPrice is not null)
            filters.Add($"CurrentPrice le {MaxPrice.Value.ToString(CultureInfo.InvariantCulture)}");

        var orderBy = Sort switch
        {
            "price_asc" => "CurrentPrice asc",
            "price_desc" => "CurrentPrice desc",
            _ => "CreatedAtUtc desc",
        };

        var skip = (PageNumber - 1) * PageSize;
        var parts = new List<string>
        {
            $"$top={PageSize}",
            $"$skip={skip}",
            "$count=true",
            $"$orderby={Uri.EscapeDataString(orderBy)}",
        };
        if (filters.Count > 0)
            parts.Add($"$filter={Uri.EscapeDataString(string.Join(" and ", filters))}");

        var res = await api.QueryListingsODataAsync(string.Join("&", parts));
        if (!res.Ok)
        {
            Error = res.Error;
            return;
        }

        Items = res.Data?.Value ?? [];
        TotalCount = res.Data?.Count ?? Items.Count;
    }

    public static string ConditionLabel(string condition) => condition switch
    {
        "New" => "Mới 100%",
        "Used" => "Đã qua sử dụng",
        "Refurbished" => "Tân trang",
        "ForParts" => "Linh kiện / Sửa chữa",
        _ => condition,
    };

    public static string ConditionBadgeClass(string condition) => condition switch
    {
        "New" => "bg-success-subtle text-success border border-success-subtle",
        "Used" => "bg-secondary-subtle text-secondary border border-secondary-subtle",
        "Refurbished" => "bg-info-subtle text-info-emphasis border border-info-subtle",
        "ForParts" => "bg-warning-subtle text-warning-emphasis border border-warning-subtle",
        _ => "bg-light text-dark border",
    };

    public static int? DiscountPercent(decimal currentPrice, decimal? previousPrice)
    {
        if (previousPrice is null || previousPrice <= currentPrice || previousPrice <= 0)
            return null;
        var pct = (int)Math.Round((previousPrice.Value - currentPrice) / previousPrice.Value * 100m, MidpointRounding.AwayFromZero);
        return Math.Max(1, pct);
    }
}
