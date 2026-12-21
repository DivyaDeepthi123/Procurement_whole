using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// Purchase requests from the EMPLOYEE's side, plus a read-only list for the SystemAdmin.
// actorId is always the logged-in user's id (from their claims), never a value from the request.
//   Actions return a ServiceResult: Success plus a short message that can be shown to the user.
//   Queries return the data; a request that doesn't exist or isn't the employee's own throws
//   KeyNotFoundException (the same way, so other employees' requests can't be discovered).
//   Not logged in / wrong role always throws UnauthorizedAccessException.
public interface IPurchaseRequestService
{
    // ---- Employee only
    // Prices are copied from the supplier offers now and stay locked. Data = the new RequestId.
    Task<ServiceResult<int>> CreateRequestAsync(int actorId, PurchaseRequestDto.Create dto);

    // Owner only, while Pending. dto.Items is the complete new list of lines.
    Task<ServiceResult> UpdateRequestAsync(int actorId, int requestId, PurchaseRequestDto.Update dto);

    // Owner only, while Pending.
    Task<ServiceResult> CancelRequestAsync(int actorId, int requestId);

    // status null = all.
    Task<List<PurchaseRequestDto.ListItem>> GetMyRequestsAsync(int actorId, string? status = null);
    Task<PurchaseRequestDto.Details> GetMyRequestByIdAsync(int actorId, int requestId);

    // ---- SystemAdmin only, read only
    // from / to are dates on CreatedAt (to includes that whole day). Throws ArgumentException if from is after to.
    Task<List<PurchaseRequestDto.ListItem>> GetAllRequestsAsync(
        int actorId,
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null
    );

    // Paged versions of GetMyRequests and GetAllRequests, filtered and counted in the database.
    // search matches the request number (and, for GetAllRequestsPage, the employee's name).
    Task<PagedResult<PurchaseRequestDto.ListItem>> GetMyRequestsPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        string? search = null
    );
    Task<PagedResult<PurchaseRequestDto.ListItem>> GetAllRequestsPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    );
}
