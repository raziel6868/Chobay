using Chobay.Api.Auth;
using Chobay.Api.DTOs;
using Chobay.Api.Services;
using Chobay.Domain.Admin;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController(IAdminService admin, IOrderService orders) : ControllerBase
{
    [HasPermission(AdminPermission.ViewDashboard)]
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard()
        => await admin.GetDashboardAsync();

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpGet("users")]
    public async Task<ActionResult<List<AdminUserDto>>> GetUsers()
        => await admin.GetUsersAsync();

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpPost("users/{id:int}/lock")]
    public async Task<IActionResult> LockUser(int id)
        => await admin.LockUserAsync(id, User.GetUserId(), User.GetPermissions()) ? NoContent() : NotFound();

    [HasPermission(AdminPermission.ManageUsers)]
    [HttpPost("users/{id:int}/unlock")]
    public async Task<IActionResult> UnlockUser(int id)
        => await admin.UnlockUserAsync(id, User.GetPermissions()) ? NoContent() : NotFound();

    [HasPermission(AdminPermission.ModerateListings)]
    [HttpGet("listings")]
    public async Task<ActionResult<List<AdminListingDto>>> GetListings()
        => await admin.GetListingsAsync();

    [HasPermission(AdminPermission.ModerateListings)]
    [HttpPost("listings/{id:int}/hide")]
    public async Task<IActionResult> HideListing(int id)
        => await admin.HideListingAsync(id) ? NoContent() : NotFound();

    [HasPermission(AdminPermission.ViewAllOrders)]
    [HttpGet("orders")]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetAllOrders()
        => await admin.GetAllOrdersAsync();

    [HasPermission(AdminPermission.ViewAllOrders | AdminPermission.ResolveDisputes)]
    [HttpPost("orders/{id:int}/confirm-transfer")]
    public async Task<ActionResult<PayResponse>> ConfirmBankTransfer(int id, ConfirmBankTransferRequest req)
    {
        var result = await orders.ConfirmBankTransferAsync(id, req);
        return result is null ? NotFound() : Ok(result);
    }
}
