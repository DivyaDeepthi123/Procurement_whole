using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

// Supplier offers: which supplier sells which product, and at what price.
public interface IProductSupplierRepository : IRepository<ProductSupplier>
{
    // Tracked, for edits. Null if the supplier doesn't offer the product.
    Task<ProductSupplier?> GetOfferAsync(int productId, int supplierId);

    // What employees choose from: active offers from active suppliers, preferred first, then cheapest.
    Task<List<ProductSupplier>> GetActiveOffersForProductAsync(int productId);

    Task<ProductSupplier?> GetPreferredOfferAsync(int productId);

    // All offers (active or not) from one supplier, with Product.
    Task<List<ProductSupplier>> GetBySupplierAsync(int supplierId);

    // Tracked, with Product and Supplier. Null if not found.
    Task<ProductSupplier?> GetWithDetailsAsync(int productSupplierId);

    // Read-only. Active offers whose product and supplier are both active, with Product (and its Category)
    // and Supplier. Ordered by product name, then preferred first, then cheapest.
    Task<List<ProductSupplier>> GetActiveWithDetailsAsync();

    // Tracked. Use before marking another offer preferred: only one per product is allowed.
    Task<List<ProductSupplier>> GetPreferredOffersToClearAsync(int productId, int exceptSupplierId);

    // Read-only. Active offers (active product and supplier) whose QuantityInStock is below their own
    // ReorderLevel, with Product (and Category) and Supplier.
    // Active offers of products whose total stock is below the product's reorder level.
    Task<List<ProductSupplier>> GetLowStockOffersAsync();

    // Every active offer of an active product from an active supplier (the New order product list).
    Task<List<ProductSupplier>> GetOrderableOffersAsync();

    // Takes quantity out of ONE offer's stock only if at least that much of it is in stock, as one SQL
    // statement. Returns the offer's stock left afterwards, or null (nothing changed) if there wasn't enough.
    // Written straight to the database: a tracked copy is not updated. Pair it with
    // IProductRepository.TryReduceStockAsync inside one transaction so the product total stays the sum.
    Task<int?> TryReduceOfferStockAsync(int productSupplierId, int quantity);

    // Adds quantity to one offer's stock as one SQL statement. Returns the offer's stock afterwards.
    // Pair it with IProductRepository.IncreaseStockAsync inside one transaction.
    Task<int> IncreaseOfferStockAsync(int productSupplierId, int quantity);
}
