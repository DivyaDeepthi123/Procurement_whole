using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Repositories;

public class PurchaseOrderRepository : Repository<PurchaseOrder>, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(AppDbContext context) : base(context) { }

    public Task<PurchaseOrder?> GetWithDetailsAsync(int purchaseOrderId) =>
        DbSet.Include(po => po.Supplier)
             .Include(po => po.CreatedByUser)
             .Include(po => po.Items).ThenInclude(i => i.Product)
             .AsSplitQuery()
             .FirstOrDefaultAsync(po => po.PurchaseOrderId == purchaseOrderId);

    public Task<List<PurchaseOrder>> GetAllWithSupplierAsync(PurchaseOrderStatus? status = null, int? supplierId = null)
    {
        var query = DbSet.AsNoTracking().Include(po => po.Supplier).AsQueryable();

        if (status.HasValue)
            query = query.Where(po => po.Status == status.Value);

        if (supplierId.HasValue)
            query = query.Where(po => po.SupplierId == supplierId.Value);

        return query.OrderByDescending(po => po.CreatedAt).ToListAsync();
    }

    public Task<List<PurchaseOrder>> GetOpenOrdersAsync() =>
        DbSet.AsNoTracking()
             .Include(po => po.Supplier)
             .Include(po => po.Items).ThenInclude(i => i.Product)
             .AsSplitQuery()
             .Where(po => po.Status == PurchaseOrderStatus.Ordered)
             .OrderBy(po => po.CreatedAt)
             .ToListAsync();

    // Numbers are zero-padded (PO-2026-0001), so the string order is also the numeric order.
    public Task<string?> GetLatestOrderNumberAsync(string prefix) =>
        DbSet.Where(po => po.OrderNumber.StartsWith(prefix))
             .OrderByDescending(po => po.OrderNumber)
             .Select(po => po.OrderNumber)
             .FirstOrDefaultAsync();
}
