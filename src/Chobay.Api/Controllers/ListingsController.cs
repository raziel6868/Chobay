using Chobay.Api.Auth;
using Chobay.Api.DTOs;
using Chobay.Api.Infrastructure;
using Chobay.Api.Services;
using Chobay.Domain.Admin;
using Chobay.Domain.Common;
using Chobay.Domain.Listings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Route("api/listings")]
public class ListingsController(IListingService listings, IListingImageStorage imageStorage) : ControllerBase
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

    [Authorize]
    [HttpPost("{id:int}/images")]
    [RequestSizeLimit(26 * 1024 * 1024)]
    public async Task<ActionResult<List<ListingImageDto>>> UploadImages(int id, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        if (files is null || files.Count == 0)
            throw new DomainException("image.required", "Vui lòng chọn ít nhất 1 tệp ảnh");

        var inputs = new List<UploadedImageInput>(files.Count);
        foreach (var file in files)
        {
            if (file.Length <= 0 || file.Length > ListingImageRules.MaxFileSizeBytes)
                throw new DomainException("image.invalid_size", "Mỗi ảnh phải có dung lượng từ 1 byte đến tối đa 5 MB");

            await using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, ct);
            inputs.Add(new UploadedImageInput(file.FileName, ms.ToArray()));
        }

        var result = await listings.UploadImagesAsync(id, User.GetUserId(), inputs, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [Authorize]
    [HttpDelete("{id:int}/images/{imageId:int}")]
    public async Task<IActionResult> DeleteImage(int id, int imageId)
        => await listings.DeleteImageAsync(id, User.GetUserId(), imageId) ? NoContent() : NotFound();

    [AllowAnonymous]
    [HttpGet("/api/uploads/listings/{fileName}")]
    public IActionResult GetUploadedImage(string fileName)
    {
        if (!imageStorage.TryResolveFile(fileName, out var physicalPath, out var contentType))
            return NotFound();

        Response.Headers.Append("X-Content-Type-Options", "nosniff");
        Response.Headers.Append("Cache-Control", "public, max-age=86400");
        return PhysicalFile(physicalPath, contentType);
    }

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
