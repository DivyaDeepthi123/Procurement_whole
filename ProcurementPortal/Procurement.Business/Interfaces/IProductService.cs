using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

public interface IProductService
{
    // ---- Products
    // Creates the product and its supplier offers in one save. Stock starts at 0.
    // Data = the new ProductId.
    Task<ServiceResult<int>> CreateProductAsync(int actorId, ProductDto.Create dto);

    // Name, product code (SKU) and category. Allowed on inactive products.
    Task<ServiceResult> UpdateProductAsync(int actorId, int productId, ProductDto.Update dto);

    Task<ServiceResult> DeactivateProductAsync(int actorId, int productId);
    Task<ServiceResult> ReactivateProductAsync(int actorId, int productId);

    // search matches product name or SKU. isActive null = all.
    Task<List<ProductDto.ListItem>> GetProductsAsync(int actorId, string? search = null, bool? isActive = null);
    Task<ProductDto.Details> GetProductByIdAsync(int actorId, int productId);

    // ---- Supplier offers (ProductSuppliers)
    // Re-activates the offer if this supplier offered the product before. Data = the ProductSupplierId.
    Task<ServiceResult<int>> AddSupplierToProductAsync(int actorId, int productId, ProductDto.SupplierOffer dto);

    // Sets the offer's price and its product's reorder level (one value per product).
    Task<ServiceResult> UpdatePriceAndReorderLevelAsync(int actorId, int productSupplierId, ProductDto.PriceAndReorder dto);

    Task<ServiceResult> DeactivateProductSupplierAsync(int actorId, int productSupplierId);

    // ---- Any logged-in user
    // One item per active offer whose product and supplier are active. Shows InStock, never the quantity.
    Task<List<ProductDto.CatalogItem>> GetEmployeeCatalogAsync(int actorId);
}
