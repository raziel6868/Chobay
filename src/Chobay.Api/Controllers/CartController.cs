using Chobay.Api.Auth;
using Chobay.BLL.DTOs;
using Chobay.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController(ICartService cart) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CartDto>> Get()
        => await cart.GetAsync(User.GetUserId());

    [HttpPost("items")]
    public async Task<IActionResult> AddItem(AddToCartRequest req)
    {
        await cart.AddItemAsync(User.GetUserId(), req);
        return NoContent();
    }

    [HttpPut("items/{listingId:int}")]
    public async Task<IActionResult> UpdateItem(int listingId, UpdateCartItemRequest req)
    {
        await cart.UpdateItemAsync(User.GetUserId(), listingId, req);
        return NoContent();
    }

    [HttpDelete("items/{listingId:int}")]
    public async Task<IActionResult> RemoveItem(int listingId)
    {
        await cart.RemoveItemAsync(User.GetUserId(), listingId);
        return NoContent();
    }
}
