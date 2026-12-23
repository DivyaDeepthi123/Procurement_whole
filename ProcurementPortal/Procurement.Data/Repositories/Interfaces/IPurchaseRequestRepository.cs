using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IPurchaseRequestRepository : IRepository<PurchaseRequest>
{
    // Tracked. Includes Employee, Approver and Items (each with Product, Supplier and ProductSupplier).
    Task<PurchaseRequest?> GetWithDetailsAsync(int requestId);

    // An employee's own requests, newest first.
    Task<List<PurchaseRequest>> GetByEmployeeAsync(int employeeId, string? status = null);

    // All requests, newest first, with Employee and Approver. Optional filters; from / to apply to CreatedAt.
    Task<List<PurchaseRequest>> GetFilteredAsync(
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null
    );

    // Pending requests raised by the manager's direct reports, oldest first.
    Task<List<PurchaseRequest>> GetPendingForManagerAsync(int managerId);

    // Records a manager's decision only if the request is still Pending. The status check and the change
    // run as ONE SQL statement (its own transaction), so two clicks or two managers can never both decide
    // the same request: the second call finds it no longer Pending and returns false.
    // Written straight to the database: an already loaded (tracked) copy of the request is not updated.
    Task<bool> TryDecideAsync(int requestId, string newStatus, int approverId, string? comments, DateTime decidedAt);

    // Requests a manager has already approved or rejected (with Employee and Approver), newest first.
    Task<List<PurchaseRequest>> GetReviewedByApproverAsync(int approverId);

    // Moves a request from one status to another only if it still has fromStatus, as ONE SQL statement
    // (also sets UpdatedAt). Returns false if its status had already changed. Written straight to the
    // database: a tracked copy is not updated.
    Task<bool> TryChangeStatusAsync(int requestId, string fromStatus, string toStatus, DateTime updatedAt);

    // Pending requests (not tracked, with Items, each with Product and Supplier) that have a line for the
    // product and/or supplier: productId only, supplierId only, or both (one supplier's offer of a product).
    Task<List<PurchaseRequest>> GetPendingContainingAsync(int? productId, int? supplierId);

    // Cancels a request with a reason (saved in ApprovalComments) only if it is still Pending, as ONE SQL
    // statement, so a request approved a moment earlier is never cancelled. Returns false if it was no longer
    // Pending. Takes part in the unit of work's open transaction, if any.
    Task<bool> TryCancelPendingAsync(int requestId, string reason, DateTime cancelledAt);

    // Highest number for the year (e.g. "PR-2026-0042"), or null. Used to generate the next one.
    Task<string?> GetLatestRequestNumberAsync(string prefix);

    // One page, with Employee and Approver, newest first. Optional filters: one employee's requests, or the
    // requests of everyone reporting to managerId; status; created between from and to; "search" matches the
    // request number or the employee's name.
    Task<PagedResult<PurchaseRequest>> GetPagedAsync(
        PageQuery page,
        int? employeeId = null,
        int? managerId = null,
        string? status = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    );
}
