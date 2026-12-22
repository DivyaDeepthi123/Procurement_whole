using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class ProductSupplierRepository : Repository<ProductSupplier>, IProductSupplierRepository
{
    public ProductSupplierRepository(AppDbContext context)
        : base(context) { }

    public Task<ProductSupplier?> GetOfferAsync(int productId, int supplierId) =>
        DbSet.FirstOrDefaultAsync(ps => ps.ProductId == productId && ps.SupplierId == supplierId);

    public Task<List<ProductSupplier>> GetActiveOffersForProductAsync(int productId) =>
        DbSet
            .AsNoTracking()
            .Include(ps => ps.Supplier)
            .Where(ps => ps.ProductId == productId && ps.IsActive && ps.Supplier.IsActive)
            .OrderByDescending(ps => ps.IsPreferred)
            .ThenBy(ps => ps.SupplierPrice)
            .ToListAsync();

    public Task<ProductSupplier?> GetPreferredOfferAsync(int productId) =>
        DbSet
            .AsNoTracking()
            .Include(ps => ps.Supplier)
            .FirstOrDefaultAsync(ps => ps.ProductId == productId && ps.IsPreferred);

    public Task<List<ProductSupplier>> GetBySupplierAsync(int supplierId) =>
        DbSet
            .AsNoTracking()
            .Include(ps => ps.Product)
            .Where(ps => ps.SupplierId == supplierId)
            .OrderBy(ps => ps.Product.ProductName)
            .ToListAsync();

    public Task<ProductSupplier?> GetWithDetailsAsync(int productSupplierId) =>
        DbSet
            .Include(ps => ps.Product)
            .Include(ps => ps.Supplier)
            .FirstOrDefaultAsync(ps => ps.ProductSupplierId == productSupplierId);

    public Task<List<ProductSupplier>> GetActiveWithDetailsAsync() =>
        DbSet
            .AsNoTracking()
            .Include(ps => ps.Product)
            .ThenInclude(p => p.Category)
            .Include(ps => ps.Supplier)
            .Where(ps => ps.IsActive && ps.Product.IsActive && ps.Supplier.IsActive)
            .OrderBy(ps => ps.Product.ProductName)
            .ThenByDescending(ps => ps.IsPreferred)
            .ThenBy(ps => ps.SupplierPrice)
            .ToListAsync();

    public Task<List<ProductSupplier>> GetPreferredOffersToClearAsync(int productId, int exceptSupplierId) =>
        DbSet
            .Where(ps => ps.ProductId == productId && ps.IsPreferred && ps.SupplierId != exceptSupplierId)
            .ToListAsync();

    // Low stock is decided per product: total stock (Products.AvailableQuantity) below the product's own
    // reorder level. Returns every active offer (active supplier) of such products, preferred first.
    public Task<List<ProductSupplier>> GetLowStockOffersAsync() =>
        OrderableOffers().Where(ps => ps.Product.AvailableQuantity < ps.Product.ReorderLevel).ToListAsync();

    public Task<List<ProductSupplier>> GetOrderableOffersAsync() => OrderableOffers().ToListAsync();

    private IQueryable<ProductSupplier> OrderableOffers() =>
        DbSet
            .AsNoTracking()
            .Include(ps => ps.Product)
            .ThenInclude(p => p.Category)
            .Include(ps => ps.Supplier)
            .Where(ps => ps.IsActive && ps.Product.IsActive && ps.Supplier.IsActive)
            .OrderBy(ps => ps.Product.ProductName)
            .ThenByDescending(ps => ps.IsPreferred)
            .ThenBy(ps => ps.SupplierPrice);

    // UPDATE ProductSuppliers SET QuantityInStock = QuantityInStock - @q WHERE ProductSupplierId = @id AND QuantityInStock >= @q
    public async Task<int?> TryReduceOfferStockAsync(int productSupplierId, int quantity)
    {
        var rows = await DbSet
            .Where(ps => ps.ProductSupplierId == productSupplierId && ps.QuantityInStock >= quantity)
            .ExecuteUpdateAsync(set => set.SetProperty(ps => ps.QuantityInStock, ps => ps.QuantityInStock - quantity));
        if (rows == 0)
            return null;

        return await DbSet
            .AsNoTracking()
            .Where(ps => ps.ProductSupplierId == productSupplierId)
            .Select(ps => ps.QuantityInStock)
            .SingleAsync();
    }

    // UPDATE ProductSuppliers SET QuantityInStock = QuantityInStock + @q WHERE ProductSupplierId = @id
    public async Task<int> IncreaseOfferStockAsync(int productSupplierId, int quantity)
    {
        await DbSet
            .Where(ps => ps.ProductSupplierId == productSupplierId)
            .ExecuteUpdateAsync(set => set.SetProperty(ps => ps.QuantityInStock, ps => ps.QuantityInStock + quantity));

        return await DbSet
            .AsNoTracking()
            .Where(ps => ps.ProductSupplierId == productSupplierId)
            .Select(ps => ps.QuantityInStock)
            .SingleAsync();
    }
}
