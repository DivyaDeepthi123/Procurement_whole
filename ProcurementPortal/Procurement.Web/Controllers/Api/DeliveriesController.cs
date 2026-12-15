using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: deliver approved purchase requests from stock.
[Route("api/deliveries")]
[Authorize(Roles = ApiRoles.InventoryAdmin)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class DeliveriesController : ApiControllerBase
{
    private readonly IDeliveryService _deliveries;

    public DeliveriesController(IDeliveryService deliveries) => _deliveries = deliveries;

    /// <summary>Approved requests waiting for delivery, oldest approval first.</summary>
    [HttpGet("approved")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApproved()
    {
        var requests = await _deliveries.GetApprovedRequestsAsync(ActorId);
        return this.Success($"{requests.Count} request(s) waiting for delivery.", requests);
    }

    /// <summary>Delivers an Approved request from stock and marks it Delivered (all or nothing).</summary>
    [HttpPost("{requestId:int}/deliver")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Deliver(int requestId) =>
        this.ToActionResult(await _deliveries.MarkDeliveredAsync(ActorId, requestId));

    /// <summary>Delivered requests, newest first. Optional filters: from, to (dates on the delivery time).</summary>
    [HttpGet("delivered")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDelivered([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var requests = await _deliveries.GetDeliveredRequestsAsync(ActorId, from, to);
        return this.Success($"{requests.Count} delivered request(s).", requests);
    }
}
