using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Constants;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class PurchaseOrderRepository : Repository<PurchaseOrder>, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(AppDbContext context)
        : base(context) { }

    public Task<PurchaseOrder?> GetWithDetailsAsync(int purchaseOrderId) =>
        DbSet
            .Include(po => po.Supplier)
            .Include(po => po.CreatedByUser)
            .Include(po => po.Items)
            .ThenInclude(i => i.Product)
            .AsSplitQuery()
            .FirstOrDefaultAsync(po => po.PurchaseOrderId == purchaseOrderId);

    public Task<List<PurchaseOrder>> GetAllWithSupplierAsync(
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null
    )
    {
        var query = DbSet.AsNoTracking().Include(po => po.Supplier).Include(po => po.CreatedByUser).AsQueryable();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(po => po.Status == status);

        if (supplierId.HasValue)
            query = query.Where(po => po.SupplierId == supplierId.Value);

        if (from.HasValue)
            query = query.Where(po => po.CreatedAt >= from.Value);

        if (to.HasValue)
            query = query.Where(po => po.CreatedAt <= to.Value);

        return query.OrderByDescending(po => po.CreatedAt).ToListAsync();
    }

    public Task<PagedResult<PurchaseOrder>> GetPagedAsync(
        PageQuery page,
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    )
    {
        var query = DbSet.AsNoTracking().Include(po => po.Supplier).Include(po => po.CreatedByUser).AsQueryable();
        if (!string.IsNullOrEmpty(status))
            query = query.Where(po => po.Status == status);
        if (supplierId.HasValue)
            query = query.Where(po => po.SupplierId == supplierId.Value);
        if (from.HasValue)
            query = query.Where(po => po.CreatedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(po => po.CreatedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(po => po.OrderNumber.Contains(term) || po.Supplier.SupplierName.Contains(term));
        }
        return query
            .OrderByDescending(po => po.CreatedAt)
            .ThenByDescending(po => po.PurchaseOrderId)
            .ToPagedResultAsync(page);
    }

    public Task<List<PurchaseOrder>> GetOpenOrdersAsync() =>
        DbSet
            .AsNoTracking()
            .Include(po => po.Supplier)
            .Include(po => po.Items)
            .ThenInclude(i => i.Product)
            .AsSplitQuery()
            .Where(po => po.Status == PurchaseOrderStatuses.Ordered)
            .OrderBy(po => po.CreatedAt)
            .ToListAsync();

    // UPDATE PurchaseOrders SET Status = @to, UpdatedAt = @now WHERE PurchaseOrderId = @id AND Status = @from
    public async Task<bool> TryChangeStatusAsync(
        int purchaseOrderId,
        string fromStatus,
        string toStatus,
        DateTime updatedAt
    )
    {
        var rows = await DbSet
            .Where(po => po.PurchaseOrderId == purchaseOrderId && po.Status == fromStatus)
            .ExecuteUpdateAsync(set =>
                set.SetProperty(po => po.Status, toStatus).SetProperty(po => po.UpdatedAt, (DateTime?)updatedAt)
            );
        return rows == 1;
    }

    // Numbers are zero-padded (PO-2026-0001), so the string order is also the numeric order.
    public Task<string?> GetLatestOrderNumberAsync(string prefix) =>
        DbSet
            .Where(po => po.OrderNumber.StartsWith(prefix))
            .OrderByDescending(po => po.OrderNumber)
            .Select(po => po.OrderNumber)
            .FirstOrDefaultAsync();
}
