using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// All data passed in and out of IProductService.
// Each nested type carries only the fields its form may post.
public static class ProductDto
{
    // ---- One supplier offer: used when creating a product and by AddSupplierToProduct.
    public class SupplierOffer
    {
        [Required]
        public int SupplierId { get; set; }

        [Range(0.01, 99999999.99)]
        public decimal SupplierPrice { get; set; }

        // At most one preferred supplier per product.
        public bool IsPreferred { get; set; }

        // This offer is low (reorder list, suggestions) when its own stock is below this level.
        [Range(0, int.MaxValue)]
        public int ReorderLevel { get; set; } = 10;
    }

    // ---- InventoryAdmin creating a product with its supplier offers.
    // Stock always starts at 0: it only goes up when a purchase order for it is received (Fulfilled).
    public class Create
    {
        [Required, MaxLength(150)]
        public string ProductName { get; set; } = string.Empty;

        // Product code.
        [Required, MaxLength(50)]
        public string SKU { get; set; } = string.Empty;

        [Required]
        public int CategoryId { get; set; }

        // Product-wide reorder level (Products.ReorderLevel): the product is low when its total stock is below it.
        // Each supplier offer also has its own reorder level (SupplierOffer.ReorderLevel).
        [Range(0, int.MaxValue)]
        public int ReorderLevel { get; set; } = 10;

        public List<SupplierOffer> Suppliers { get; set; } = new();
    }

    // ---- InventoryAdmin editing a product's descriptive columns.
    // Id, CreatedAt, IsActive and stock are never changed here.
    public class Update
    {
        [Required, MaxLength(150)]
        public string ProductName { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string SKU { get; set; } = string.Empty;

        [Required]
        public int CategoryId { get; set; }

        // Product-wide reorder level. Null leaves it unchanged.
        [Range(0, int.MaxValue)]
        public int? ReorderLevel { get; set; }
    }

    // ---- Price and reorder level of one supplier offer (both stored on ProductSuppliers).
    public class PriceAndReorder
    {
        [Range(0.01, 99999999.99)]
        public decimal SupplierPrice { get; set; }

        [Range(0, int.MaxValue)]
        public int ReorderLevel { get; set; }
    }

    // ---- Product list row (InventoryAdmin).
    public class ListItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int AvailableQuantity { get; set; }
        public int ReorderLevel { get; set; }
        public bool IsActive { get; set; }
    }

    // ---- One product with all its supplier offers (InventoryAdmin).
    public class Details : ListItem
    {
        public int CategoryId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<OfferItem> Suppliers { get; set; } = new();
    }

    // ---- One supplier offer of a product, as shown to the InventoryAdmin.
    public class OfferItem
    {
        public int ProductSupplierId { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public bool SupplierIsActive { get; set; }
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }
        public bool IsActive { get; set; }

        // Stock bought from this supplier and the offer's own reorder level.
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public bool IsLow => IsActive && QuantityInStock < ReorderLevel;
    }

    // ---- One orderable offer in the employee catalog. Never contains the stock quantity.
    public class CatalogItem
    {
        public int ProductSupplierId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }
        public bool InStock { get; set; }
    }
}
