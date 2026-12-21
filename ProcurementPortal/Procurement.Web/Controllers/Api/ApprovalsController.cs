using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// Manager: review, approve and reject their team's purchase requests.
[Route("api/approvals")]
[Authorize(Roles = ApiRoles.Manager)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class ApprovalsController : ApiControllerBase
{
    private readonly IApprovalService _approvals;

    public ApprovalsController(IApprovalService approvals)
    {
        _approvals = approvals;
    }

    /// <summary>Pending requests from the manager's team, oldest first.</summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending()
    {
        var requests = await _approvals.GetPendingRequestsForMyTeamAsync(ActorId);
        return this.Success($"{requests.Count} request(s) waiting for your decision.", requests);
    }

    /// <summary>All requests of the manager's team in any status, newest first, one page at a time.
    /// Optional filters: status, search (request number or employee name), page, pageSize.</summary>
    [HttpGet("team")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTeamRequests(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageQuery.DefaultPageSize
    )
    {
        var result = await _approvals.GetTeamRequestsAsync(ActorId, new PageQuery(page, pageSize), status, search);
        return this.Success($"{result.TotalCount} request(s); page {result.Page} of {result.TotalPages}.", result);
    }

    /// <summary>One request from the manager's team, with items, locked prices and total.</summary>
    [HttpGet("{requestId:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int requestId)
    {
        return this.Success("Request details.", await _approvals.GetRequestForApprovalAsync(ActorId, requestId));
    }

    /// <summary>Approves a Pending request (comments optional).</summary>
    [HttpPost("{requestId:int}/approve")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(int requestId, ApprovalDto.Decision dto)
    {
        return this.ToActionResult(await _approvals.ApproveAsync(ActorId, requestId, dto));
    }

    /// <summary>Rejects a Pending request (comments required).</summary>
    [HttpPost("{requestId:int}/reject")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(int requestId, ApprovalDto.Decision dto)
    {
        return this.ToActionResult(await _approvals.RejectAsync(ActorId, requestId, dto));
    }

    /// <summary>Requests the manager approved or rejected, newest decision first.</summary>
    [HttpGet("my-decisions")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyDecisions()
    {
        var requests = await _approvals.GetMyDecisionsAsync(ActorId);
        return this.Success($"{requests.Count} decision(s).", requests);
    }
}
