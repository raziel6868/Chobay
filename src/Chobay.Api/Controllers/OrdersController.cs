using Chobay.Api.Auth;
using Chobay.BLL.DTOs;
using Chobay.BLL.Services;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController(IOrderService orders, IFeedbackService feedbacks) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetMyOrders()
        => await orders.GetMyOrdersAsync(User.GetUserId());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetailDto>> GetById(int id)
    {
        var dto = await orders.GetByIdAsync(id, User.GetUserId(), User.GetPermissions());
        return dto is null ? NotFound() : dto;
    }

    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<PayResponse>> Pay(
        int id,
        PayRequest req,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        var result = await orders.PayAsync(id, User.GetUserId(), req, idempotencyKey);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancelOrderRequest req)
        => await orders.CancelAsync(id, User.GetUserId(), User.GetPermissions(), req)
            ? NoContent()
            : NotFound();

    [HttpGet("/api/seller/orders")]
    public async Task<ActionResult<List<OrderSummaryDto>>> GetSellerOrders([FromQuery] OrderStatus? status)
        => await orders.GetSellerOrdersAsync(User.GetUserId(), status);

    [HttpPost("{id:int}/ship")]
    public async Task<IActionResult> Ship(int id, ShipOrderRequest req)
        => await orders.ShipAsync(id, User.GetUserId(), req) ? NoContent() : NotFound();

    [HttpPost("{id:int}/confirm-delivery")]
    public async Task<IActionResult> ConfirmDelivery(int id)
        => await orders.ConfirmDeliveryAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id)
        => await orders.CompleteAsync(id, User.GetUserId()) ? NoContent() : NotFound();

    [HttpPost("{id:int}/feedback")]
    public async Task<ActionResult<object>> LeaveFeedback(int id, LeaveFeedbackRequest req)
    {
        var feedbackId = await feedbacks.LeaveFeedbackAsync(id, User.GetUserId(), req);
        return feedbackId is null
            ? NotFound()
            : StatusCode(StatusCodes.Status201Created, new { id = feedbackId.Value });
    }

    [AllowAnonymous]
    [HttpGet("/api/sellers/{id:int}/feedback-summary")]
    public async Task<ActionResult<FeedbackSummary>> GetSellerFeedbackSummary(int id)
        => await feedbacks.GetSellerFeedbackSummaryAsync(id);

    /// <summary>
    /// Báo cáo doanh thu người bán (PRN232 Ch3 Content Negotiation):
    /// trả JSON mặc định hoặc CSV nếu gửi Accept: text/csv.
    /// </summary>
    [HttpGet("/api/seller/sales-report")]
    public async Task<ActionResult<List<SalesReportRow>>> GetSalesReport([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        => await orders.GetSalesReportAsync(User.GetUserId(), from, to);
}
