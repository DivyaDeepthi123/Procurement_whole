using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// The MANAGER's side of purchase requests: review, approve, reject. Managers never create requests.
// actorId is always the logged-in user's id (from their claims), never a value from the request.
//   Actions return a ServiceResult: Success plus a short message that can be shown to the user.
//   Queries return the data; a request that doesn't exist or isn't from the manager's own team throws
//   KeyNotFoundException (the same way, so other teams' requests can't be discovered).
//   Not logged in / not a Manager always throws UnauthorizedAccessException.
// The only status changes here: Pending -> Approved and Pending -> Rejected.
public interface IApprovalService
{
    // Pending requests from employees whose ManagerId is the actor, oldest first.
    Task<List<PurchaseRequestDto.ListItem>> GetPendingRequestsForMyTeamAsync(int actorId);

    // One request from the actor's team, with its items, locked prices and total (any status).
    Task<PurchaseRequestDto.Details> GetRequestForApprovalAsync(int actorId, int requestId);

    // Comments optional.
    Task<ServiceResult> ApproveAsync(int actorId, int requestId, ApprovalDto.Decision dto);

    // Comments required (the employee sees why).
    Task<ServiceResult> RejectAsync(int actorId, int requestId, ApprovalDto.Decision dto);

    // Requests the actor approved or rejected, newest decision first.
    Task<List<PurchaseRequestDto.ListItem>> GetMyDecisionsAsync(int actorId);

    // Every request (any status, cancelled included) of the employees who report to the actor, one page at a
    // time. search matches the request number or the employee's name.
    Task<PagedResult<PurchaseRequestDto.ListItem>> GetTeamRequestsAsync(int actorId, PageQuery page,
        string? status = null, string? search = null);
}
