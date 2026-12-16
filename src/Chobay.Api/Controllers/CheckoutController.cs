using Chobay.Api.Auth;
using Chobay.Api.DTOs;
using Chobay.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/checkout")]
public class CheckoutController(ICheckoutService checkout) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<List<CheckoutOrderDto>>> Checkout(CheckoutRequest req)
    {
        var result = await checkout.CheckoutAsync(User.GetUserId(), req);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
