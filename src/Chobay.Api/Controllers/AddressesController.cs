using Chobay.Api.Auth;
using Chobay.BLL.DTOs;
using Chobay.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/addresses")]
public class AddressesController(IAddressService addresses) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AddressDto>>> GetMine()
        => await addresses.GetMineAsync(User.GetUserId());

    [HttpPost]
    public async Task<ActionResult<AddressDto>> Create(CreateAddressRequest req)
    {
        var dto = await addresses.CreateAsync(User.GetUserId(), req);
        return CreatedAtAction(nameof(GetMine), dto);
    }
}
