using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// Employee: their own purchase requests. SystemAdmin: all requests, read only.
[Route("api/purchase-requests")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class PurchaseRequestsController : ApiControllerBase
{
    private readonly IPurchaseRequestService _requests;

    public PurchaseRequestsController(IPurchaseRequestService requests)
    {
        _requests = requests;
    }

    // ---------------------------------------------------------------- Employee

    /// <summary>Employee: raises a request; prices are copied from the offers and locked. data = the new RequestId.</summary>
    [HttpPost]
    [Authorize(Roles = ApiRoles.Employee)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(PurchaseRequestDto.Create dto)
    {
        return this.ToCreatedResult(await _requests.CreateRequestAsync(ActorId, dto));
    }

    /// <summary>Employee: replaces the item list of their own Pending request (existing lines keep their locked price).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = ApiRoles.Employee)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, PurchaseRequestDto.Update dto)
    {
        return this.ToActionResult(await _requests.UpdateRequestAsync(ActorId, id, dto));
    }

    /// <summary>Employee: cancels their own Pending request.</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = ApiRoles.Employee)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int id)
    {
        return this.ToActionResult(await _requests.CancelRequestAsync(ActorId, id));
    }

    /// <summary>Employee: lists their own requests. Optional filter: status.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = ApiRoles.Employee)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine([FromQuery] string? status)
    {
        var requests = await _requests.GetMyRequestsAsync(ActorId, status);
        return this.Success($"{requests.Count} request(s).", requests);
    }

    /// <summary>Employee: returns one of their own requests with its items and locked prices.</summary>
    [HttpGet("mine/{id:int}")]
    [Authorize(Roles = ApiRoles.Employee)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMineById(int id)
    {
        return this.Success("Request details.", await _requests.GetMyRequestByIdAsync(ActorId, id));
    }

    // ---------------------------------------------------------------- SystemAdmin (read only)

    /// <summary>SystemAdmin: lists all requests, newest first. Optional filters: status, employeeId, from, to (dates on CreatedAt).</summary>
    [HttpGet]
    [Authorize(Roles = ApiRoles.SystemAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status,
        [FromQuery] int? employeeId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to
    )
    {
        var requests = await _requests.GetAllRequestsAsync(ActorId, status, employeeId, from, to);
        return this.Success($"{requests.Count} request(s).", requests);
    }
}
