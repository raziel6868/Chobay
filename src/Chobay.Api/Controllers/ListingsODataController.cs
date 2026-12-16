using Chobay.BLL.Services;
using Chobay.DAL.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;

namespace Chobay.Api.Controllers;

[Route("odata")]
public class ListingsODataController(IListingService listings) : ODataController
{
    /// <summary>
    /// OData endpoint (BR-CAT-02): chỉ trả tin Published (Status = 1) và đang bán (Stock >= 0).
    /// Tận dụng dấu của cột Stock (bài giảng lật bit): Stock >= 0 nghĩa là đang kinh doanh.
    /// </summary>
    [HttpGet("Listings")]
    [EnableQuery(
        MaxTop = 50,
        AllowedQueryOptions = AllowedQueryOptions.Filter
                            | AllowedQueryOptions.OrderBy
                            | AllowedQueryOptions.Top
                            | AllowedQueryOptions.Skip
                            | AllowedQueryOptions.Count
                            | AllowedQueryOptions.Select)]
    public IQueryable<ListingODataDto> Get()
        => listings.QueryCatalogOData();
}
