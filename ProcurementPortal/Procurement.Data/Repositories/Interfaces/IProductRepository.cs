using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IProductRepository : IRepository<Product>
{
    // With Category. Optional filters: name/SKU search text and category.
    Task<List<Product>> GetAllWithCategoryAsync(string? search = null, int? categoryId = null, bool activeOnly = false);

    // One page, with Category, filtered and counted in the database. Active products first, then by name.
    // lowStockOnly: only products whose total stock is below the product's reorder level.
    Task<PagedResult<Product>> GetPagedAsync(
        PageQuery page,
        string? search = null,
        int? categoryId = null,
        bool? isActive = null,
        bool lowStockOnly = false
    );

    // With Category and the product's supplier offers (and each offer's Supplier).
    Task<Product?> GetWithDetailsAsync(int productId);

    Task<Product?> GetBySkuAsync(string sku);
    Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null);

    // Takes quantity out of stock only if at least that much is available, as ONE SQL statement, so two
    // deliveries can never both use the same units. Returns the stock left afterwards, or null (nothing
    // changed) if there wasn't enough. Written straight to the database: a tracked copy is not updated.
    Task<int?> TryReduceStockAsync(int productId, int quantity, DateTime updatedAt);

    // Adds quantity to stock as ONE SQL statement (no lost updates when two changes happen together).
    // Returns the stock afterwards. Written straight to the database: a tracked copy is not updated.
    Task<int> IncreaseStockAsync(int productId, int quantity, DateTime updatedAt);

    // Active products at or below their ReorderLevel.
    Task<List<Product>> GetLowStockAsync();
}
