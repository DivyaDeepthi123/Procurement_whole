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

    // Tracked. Use before marking another offer preferred: only one per product is allowed.
    Task<List<ProductSupplier>> GetPreferredOffersToClearAsync(int productId, int exceptSupplierId);
}
