using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class ProductRepository : Repository<Product>, IProductRepository
{
    public ProductRepository(AppDbContext context)
        : base(context) { }

    public Task<List<Product>> GetAllWithCategoryAsync(
        string? search = null,
        int? categoryId = null,
        bool activeOnly = false
    )
    {
        var query = DbSet.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.ProductName.Contains(term) || p.SKU.Contains(term));
        }

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (activeOnly)
            query = query.Where(p => p.IsActive);

        return query.OrderBy(p => p.ProductName).ToListAsync();
    }

    public Task<PagedResult<Product>> GetPagedAsync(
        PageQuery page,
        string? search = null,
        int? categoryId = null,
        bool? isActive = null,
        bool lowStockOnly = false
    )
    {
        var query = DbSet.AsNoTracking().Include(p => p.Category).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.ProductName.Contains(term) || p.SKU.Contains(term) || p.Category.CategoryName.Contains(term)
            );
        }
        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);
        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);
        if (lowStockOnly)
            query = query.Where(p => p.AvailableQuantity < p.ReorderLevel);

        return query
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.ProductName)
            .ThenBy(p => p.ProductId)
            .ToPagedResultAsync(page);
    }

    public Task<Product?> GetWithDetailsAsync(int productId) =>
        DbSet
            .Include(p => p.Category)
            .Include(p => p.ProductSuppliers)
            .ThenInclude(ps => ps.Supplier)
            .FirstOrDefaultAsync(p => p.ProductId == productId);

    public Task<Product?> GetBySkuAsync(string sku) => DbSet.FirstOrDefaultAsync(p => p.SKU == sku);

    public Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null) =>
        DbSet.AnyAsync(p => p.SKU == sku && p.ProductId != excludeProductId);

    // UPDATE Products SET AvailableQuantity = AvailableQuantity - @q ... WHERE ProductId = @id AND AvailableQuantity >= @q
    public async Task<int?> TryReduceStockAsync(int productId, int quantity, DateTime updatedAt)
    {
        var rows = await DbSet
            .Where(p => p.ProductId == productId && p.AvailableQuantity >= quantity)
            .ExecuteUpdateAsync(set =>
                set.SetProperty(p => p.AvailableQuantity, p => p.AvailableQuantity - quantity)
                    .SetProperty(p => p.UpdatedAt, (DateTime?)updatedAt)
            );
        if (rows == 0)
            return null;

        return await DbSet
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .Select(p => p.AvailableQuantity)
            .SingleAsync();
    }

    // UPDATE Products SET AvailableQuantity = AvailableQuantity + @q, UpdatedAt = @now WHERE ProductId = @id
    public async Task<int> IncreaseStockAsync(int productId, int quantity, DateTime updatedAt)
    {
        await DbSet
            .Where(p => p.ProductId == productId)
            .ExecuteUpdateAsync(set =>
                set.SetProperty(p => p.AvailableQuantity, p => p.AvailableQuantity + quantity)
                    .SetProperty(p => p.UpdatedAt, (DateTime?)updatedAt)
            );

        return await DbSet
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .Select(p => p.AvailableQuantity)
            .SingleAsync();
    }

    public Task<List<Product>> GetLowStockAsync() =>
        DbSet
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.AvailableQuantity <= p.ReorderLevel)
            .OrderBy(p => p.AvailableQuantity)
            .ToListAsync();
}
