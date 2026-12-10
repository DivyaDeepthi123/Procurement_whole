using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class ProductRepository : Repository<Product>, IProductRepository
{
    public ProductRepository(AppDbContext context) : base(context) { }

    public Task<List<Product>> GetAllWithCategoryAsync(string? search = null, int? categoryId = null, bool activeOnly = false)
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

    public Task<Product?> GetWithDetailsAsync(int productId) =>
        DbSet.Include(p => p.Category)
             .Include(p => p.ProductSuppliers)
                .ThenInclude(ps => ps.Supplier)
             .FirstOrDefaultAsync(p => p.ProductId == productId);

    public Task<Product?> GetBySkuAsync(string sku) =>
        DbSet.FirstOrDefaultAsync(p => p.SKU == sku);

    public Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null) =>
        DbSet.AnyAsync(p => p.SKU == sku && p.ProductId != excludeProductId);

    public Task<List<Product>> GetLowStockAsync() =>
        DbSet.AsNoTracking()
             .Include(p => p.Category)
             .Where(p => p.IsActive && p.AvailableQuantity <= p.ReorderLevel)
             .OrderBy(p => p.AvailableQuantity)
             .ToListAsync();
}
