using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Repositories.Interfaces;

public interface IPurchaseRequestRepository : IRepository<PurchaseRequest>
{
    // Tracked. Includes Employee, Approver and Items (each with Product and Supplier).
    Task<PurchaseRequest?> GetWithDetailsAsync(int requestId);

    // An employee's own requests, newest first.
    Task<List<PurchaseRequest>> GetByEmployeeAsync(int employeeId, RequestStatus? status = null);

    // Pending requests raised by the manager's direct reports, oldest first.
    Task<List<PurchaseRequest>> GetPendingForManagerAsync(int managerId);

    // Requests a manager has already approved or rejected, newest first.
    Task<List<PurchaseRequest>> GetReviewedByApproverAsync(int approverId);

    // Approved requests with items not fully issued yet, for the inventory admin.
    Task<List<PurchaseRequest>> GetApprovedAwaitingIssueAsync();

    // Highest number for the year (e.g. "PR-2026-0042"), or null. Used to generate the next one.
    Task<string?> GetLatestRequestNumberAsync(string prefix);
}
