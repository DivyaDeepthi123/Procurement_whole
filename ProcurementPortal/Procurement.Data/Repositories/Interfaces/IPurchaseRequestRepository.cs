using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IPurchaseRequestRepository : IRepository<PurchaseRequest>
{
    // Tracked. Includes Employee, Approver and Items (each with Product, Supplier and ProductSupplier).
    Task<PurchaseRequest?> GetWithDetailsAsync(int requestId);

    // An employee's own requests, newest first.
    Task<List<PurchaseRequest>> GetByEmployeeAsync(int employeeId, string? status = null);

    // All requests, newest first, with Employee and Approver. Optional filters; from / to apply to CreatedAt.
    Task<List<PurchaseRequest>> GetFilteredAsync(string? status = null, int? employeeId = null, DateTime? from = null, DateTime? to = null);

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

    // Delivered requests (with Employee and Approver), newest delivery first. from / to apply to
    // UpdatedAt, which holds the delivery time.
    Task<List<PurchaseRequest>> GetDeliveredAsync(DateTime? from = null, DateTime? to = null);

    // Approved requests with items not fully issued yet (with Employee, Approver and Items), oldest approval first.
    Task<List<PurchaseRequest>> GetApprovedAwaitingIssueAsync();

    // Highest number for the year (e.g. "PR-2026-0042"), or null. Used to generate the next one.
    Task<string?> GetLatestRequestNumberAsync(string prefix);
}
