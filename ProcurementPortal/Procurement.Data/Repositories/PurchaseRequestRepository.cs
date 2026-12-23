using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class PurchaseRequestRepository : Repository<PurchaseRequest>, IPurchaseRequestRepository
{
    public PurchaseRequestRepository(AppDbContext context)
        : base(context) { }

    public Task<PurchaseRequest?> GetWithDetailsAsync(int requestId) =>
        DbSet
            .Include(pr => pr.Employee)
            .Include(pr => pr.Approver)
            .Include(pr => pr.Items)
            .ThenInclude(i => i.Product)
            .Include(pr => pr.Items)
            .ThenInclude(i => i.Supplier)
            .Include(pr => pr.Items)
            .ThenInclude(i => i.ProductSupplier)
            .AsSplitQuery()
            .FirstOrDefaultAsync(pr => pr.RequestId == requestId);

    public Task<List<PurchaseRequest>> GetByEmployeeAsync(int employeeId, string? status = null)
    {
        var query = DbSet
            .AsNoTracking()
            .Include(pr => pr.Employee)
            .Include(pr => pr.Approver)
            .Where(pr => pr.EmployeeId == employeeId);

        if (!string.IsNullOrEmpty(status))
            query = query.Where(pr => pr.Status == status);

        return query.OrderByDescending(pr => pr.CreatedAt).ToListAsync();
    }

    public Task<List<PurchaseRequest>> GetFilteredAsync(
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null
    )
    {
        var query = DbSet.AsNoTracking().Include(pr => pr.Employee).Include(pr => pr.Approver).AsQueryable();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(pr => pr.Status == status);

        if (employeeId.HasValue)
            query = query.Where(pr => pr.EmployeeId == employeeId.Value);

        if (from.HasValue)
            query = query.Where(pr => pr.CreatedAt >= from.Value);

        if (to.HasValue)
            query = query.Where(pr => pr.CreatedAt <= to.Value);

        return query.OrderByDescending(pr => pr.CreatedAt).ToListAsync();
    }

    public Task<PagedResult<PurchaseRequest>> GetPagedAsync(
        PageQuery page,
        int? employeeId = null,
        int? managerId = null,
        string? status = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    )
    {
        var query = DbSet.AsNoTracking().Include(pr => pr.Employee).Include(pr => pr.Approver).AsQueryable();
        if (employeeId.HasValue)
            query = query.Where(pr => pr.EmployeeId == employeeId.Value);
        // A manager's view: only requests of active team members (a deactivated employee's requests are hidden).
        if (managerId.HasValue)
            query = query.Where(pr => pr.Employee.ManagerId == managerId.Value && pr.Employee.IsActive);
        if (!string.IsNullOrEmpty(status))
            query = query.Where(pr => pr.Status == status);
        if (from.HasValue)
            query = query.Where(pr => pr.CreatedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(pr => pr.CreatedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(pr =>
                pr.RequestNumber.Contains(term) || (pr.Employee.FirstName + " " + pr.Employee.LastName).Contains(term)
            );
        }
        return query
            .OrderByDescending(pr => pr.CreatedAt)
            .ThenByDescending(pr => pr.RequestId)
            .ToPagedResultAsync(page);
    }

    public Task<List<PurchaseRequest>> GetPendingForManagerAsync(int managerId) =>
        DbSet
            .AsNoTracking()
            .Include(pr => pr.Employee)
            .Include(pr => pr.Items)
            .ThenInclude(i => i.Product)
            .AsSplitQuery()
            .Where(pr => pr.Status == "Pending" && pr.Employee.ManagerId == managerId && pr.Employee.IsActive)
            .OrderBy(pr => pr.CreatedAt)
            .ToListAsync();

    // UPDATE PurchaseRequests SET ... WHERE RequestId = @id AND Status = 'Pending'
    public async Task<bool> TryDecideAsync(
        int requestId,
        string newStatus,
        int approverId,
        string? comments,
        DateTime decidedAt
    )
    {
        var rows = await DbSet
            .Where(pr => pr.RequestId == requestId && pr.Status == "Pending")
            .ExecuteUpdateAsync(set =>
                set.SetProperty(pr => pr.Status, newStatus)
                    .SetProperty(pr => pr.ApproverId, (int?)approverId)
                    .SetProperty(pr => pr.ApprovalComments, comments)
                    .SetProperty(pr => pr.UpdatedAt, (DateTime?)decidedAt)
            );
        return rows == 1;
    }

    public Task<List<PurchaseRequest>> GetReviewedByApproverAsync(int approverId) =>
        DbSet
            .AsNoTracking()
            .Include(pr => pr.Employee)
            .Include(pr => pr.Approver)
            .Where(pr => pr.ApproverId == approverId && pr.Employee.IsActive)
            .OrderByDescending(pr => pr.UpdatedAt)
            .ToListAsync();

    public async Task<bool> TryChangeStatusAsync(int requestId, string fromStatus, string toStatus, DateTime updatedAt)
    {
        var rows = await DbSet
            .Where(pr => pr.RequestId == requestId && pr.Status == fromStatus)
            .ExecuteUpdateAsync(set =>
                set.SetProperty(pr => pr.Status, toStatus).SetProperty(pr => pr.UpdatedAt, (DateTime?)updatedAt)
            );
        return rows == 1;
    }

    public Task<List<PurchaseRequest>> GetPendingContainingAsync(int? productId, int? supplierId) =>
        DbSet
            .AsNoTracking()
            .Include(pr => pr.Items)
            .ThenInclude(i => i.Product)
            .Include(pr => pr.Items)
            .ThenInclude(i => i.Supplier)
            .AsSplitQuery()
            .Where(pr =>
                pr.Status == "Pending"
                && pr.Items.Any(i =>
                    (productId == null || i.ProductId == productId) && (supplierId == null || i.SupplierId == supplierId)
                )
            )
            .ToListAsync();

    public async Task<bool> TryCancelPendingAsync(int requestId, string reason, DateTime cancelledAt)
    {
        var rows = await DbSet
            .Where(pr => pr.RequestId == requestId && pr.Status == "Pending")
            .ExecuteUpdateAsync(set =>
                set.SetProperty(pr => pr.Status, "Cancelled")
                    .SetProperty(pr => pr.ApprovalComments, reason)
                    .SetProperty(pr => pr.UpdatedAt, (DateTime?)cancelledAt)
            );
        return rows == 1;
    }

    public Task<string?> GetLatestRequestNumberAsync(string prefix) =>
        DbSet
            .Where(pr => pr.RequestNumber.StartsWith(prefix))
            .OrderByDescending(pr => pr.RequestNumber)
            .Select(pr => pr.RequestNumber)
            .FirstOrDefaultAsync();
}
