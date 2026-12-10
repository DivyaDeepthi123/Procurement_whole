using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Repositories;

public class PurchaseRequestRepository : Repository<PurchaseRequest>, IPurchaseRequestRepository
{
    public PurchaseRequestRepository(AppDbContext context) : base(context) { }

    public Task<PurchaseRequest?> GetWithDetailsAsync(int requestId) =>
        DbSet.Include(pr => pr.Employee)
             .Include(pr => pr.Approver)
             .Include(pr => pr.Items).ThenInclude(i => i.Product)
             .Include(pr => pr.Items).ThenInclude(i => i.Supplier)
             .AsSplitQuery()
             .FirstOrDefaultAsync(pr => pr.RequestId == requestId);

    public Task<List<PurchaseRequest>> GetByEmployeeAsync(int employeeId, RequestStatus? status = null)
    {
        var query = DbSet.AsNoTracking()
                         .Include(pr => pr.Approver)
                         .Where(pr => pr.EmployeeId == employeeId);

        if (status.HasValue)
            query = query.Where(pr => pr.Status == status.Value);

        return query.OrderByDescending(pr => pr.CreatedAt).ToListAsync();
    }

    public Task<List<PurchaseRequest>> GetPendingForManagerAsync(int managerId) =>
        DbSet.AsNoTracking()
             .Include(pr => pr.Employee)
             .Include(pr => pr.Items).ThenInclude(i => i.Product)
             .AsSplitQuery()
             .Where(pr => pr.Status == RequestStatus.Pending && pr.Employee.ManagerId == managerId)
             .OrderBy(pr => pr.CreatedAt)
             .ToListAsync();

    public Task<List<PurchaseRequest>> GetReviewedByApproverAsync(int approverId) =>
        DbSet.AsNoTracking()
             .Include(pr => pr.Employee)
             .Where(pr => pr.ApproverId == approverId)
             .OrderByDescending(pr => pr.ApprovalDate)
             .ToListAsync();

    public Task<List<PurchaseRequest>> GetApprovedAwaitingIssueAsync() =>
        DbSet.AsNoTracking()
             .Include(pr => pr.Employee)
             .Include(pr => pr.Items).ThenInclude(i => i.Product)
             .AsSplitQuery()
             .Where(pr => pr.Status == RequestStatus.Approved
                          && pr.Items.Any(i => i.QuantityIssued < i.Quantity))
             .OrderBy(pr => pr.ApprovalDate)
             .ToListAsync();

    // Numbers are zero-padded (PR-2026-0001), so the string order is also the numeric order.
    public Task<string?> GetLatestRequestNumberAsync(string prefix) =>
        DbSet.Where(pr => pr.RequestNumber.StartsWith(prefix))
             .OrderByDescending(pr => pr.RequestNumber)
             .Select(pr => pr.RequestNumber)
             .FirstOrDefaultAsync();
}
