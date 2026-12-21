using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class InventoryTransactionRepository : Repository<InventoryTransaction>, IInventoryTransactionRepository
{
    public InventoryTransactionRepository(AppDbContext context)
        : base(context) { }

    public Task<List<InventoryTransaction>> GetByProductAsync(int productId) =>
        DbSet
            .AsNoTracking()
            .Include(t => t.PerformedByUser)
            .Where(t => t.ProductId == productId)
            .OrderByDescending(t => t.TransactionDate)
            .ToListAsync();

    public Task<List<InventoryTransaction>> GetFilteredAsync(
        string? type = null,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null
    )
    {
        var query = DbSet
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.ProductSupplier)
            .ThenInclude(ps => ps!.Supplier)
            .Include(t => t.PerformedByUser)
            .AsQueryable();

        if (!string.IsNullOrEmpty(type))
            query = query.Where(t => t.TransactionType == type);

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);

        if (from.HasValue)
            query = query.Where(t => t.TransactionDate >= from.Value);

        if (to.HasValue)
            query = query.Where(t => t.TransactionDate <= to.Value);

        return query.OrderByDescending(t => t.TransactionDate).ToListAsync();
    }

    public Task<PagedResult<InventoryTransaction>> GetPagedAsync(
        PageQuery page,
        string? type = null,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null,
        string? search = null
    )
    {
        var query = DbSet
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.ProductSupplier)
            .ThenInclude(ps => ps!.Supplier)
            .Include(t => t.PerformedByUser)
            .AsQueryable();
        if (!string.IsNullOrEmpty(type))
            query = query.Where(t => t.TransactionType == type);
        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);
        if (from.HasValue)
            query = query.Where(t => t.TransactionDate >= from.Value);
        if (to.HasValue)
            query = query.Where(t => t.TransactionDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.Product.ProductName.Contains(term)
                || t.Product.SKU.Contains(term)
                || (t.Remarks != null && t.Remarks.Contains(term))
            );
        }
        return query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.TransactionId)
            .ToPagedResultAsync(page);
    }

    public Task<List<InventoryTransaction>> GetByPurchaseOrderAsync(int purchaseOrderId) =>
        DbSet
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.PerformedByUser)
            .Where(t => t.PurchaseOrderId == purchaseOrderId)
            .OrderByDescending(t => t.TransactionDate)
            .ToListAsync();

    public Task<List<InventoryTransaction>> GetByPurchaseRequestAsync(int purchaseRequestId) =>
        DbSet
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.PerformedByUser)
            .Where(t => t.PurchaseRequestId == purchaseRequestId)
            .OrderByDescending(t => t.TransactionDate)
            .ToListAsync();
}
