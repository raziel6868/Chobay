using Chobay.Api.Auth;
using Chobay.Api.DTOs;
using Chobay.Api.Services;
using Chobay.Domain.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Route("api/listings")]
public class ListingsController(IListingService listings) : ControllerBase
{
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<object>> Create(CreateListingRequest req)
    {
        var id = await listings.CreateDraftAsync(User.GetUserId(), req);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [Authorize]
    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id)
        => await listings.PublishAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [Authorize]
    [HttpPost("{id:int}/pause")]
    public async Task<IActionResult> Pause(int id)
        => await listings.PauseAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [Authorize]
    [HttpPost("{id:int}/resume")]
    public async Task<IActionResult> Resume(int id)
        => await listings.ResumeAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [Authorize]
    [HttpPost("{id:int}/end")]
    public async Task<IActionResult> End(int id)
        => await listings.EndAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [Authorize]
    [HttpPost("{id:int}/prices")]
    public async Task<IActionResult> ChangePrice(int id, ChangePriceRequest req)
        => await listings.ChangePriceAsync(id, User.GetUserId(), req) ? NoContent() : NotFound();

    [Authorize]
    [HttpDelete("{id:int}/prices")]
    public async Task<IActionResult> CancelScheduledPrice(int id, [FromQuery] DateTime effectiveFromUtc)
        => await listings.CancelScheduledPriceAsync(id, User.GetUserId(), effectiveFromUtc) ? NoContent() : NotFound();

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ListingDetailDto>> GetById(int id)
    {
        int? callerId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        var canModerate = User.Identity?.IsAuthenticated == true
            && Permissions.HasAll(User.GetPermissions(), AdminPermission.ModerateListings);
        var dto = await listings.GetDetailAsync(id, callerId, canModerate);
        return dto is null ? NotFound() : dto;
    }

    [Authorize]
    [HttpGet("/api/seller/listings")]
    public async Task<ActionResult<List<SellerListingDto>>> GetMyListings()
        => await listings.GetSellerListingsAsync(User.GetUserId());
}
