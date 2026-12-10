using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IProductRepository : IRepository<Product>
{
    // With Category. Optional filters: name/SKU search text and category.
    Task<List<Product>> GetAllWithCategoryAsync(string? search = null, int? categoryId = null, bool activeOnly = false);

    // With Category and the product's supplier offers (and each offer's Supplier).
    Task<Product?> GetWithDetailsAsync(int productId);

    Task<Product?> GetBySkuAsync(string sku);
    Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null);

    // Active products at or below their ReorderLevel.
    Task<List<Product>> GetLowStockAsync();
}
