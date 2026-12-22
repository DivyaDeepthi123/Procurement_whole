using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// All data passed in and out of IPurchaseOrderService. Status values: see Constants.PurchaseOrderStatuses.
public static class PurchaseOrderDto
{
    // ---- One line of an order. The price is not posted: it is copied from the supplier's offer.
    public class ItemInput
    {
        [Required]
        public int ProductId { get; set; }

        [Range(1, int.MaxValue)]
        public int QuantityOrdered { get; set; }
    }

    // ---- InventoryAdmin placing an order with one supplier.
    public class Create
    {
        [Required]
        public int SupplierId { get; set; }

        [MinLength(1)]
        public List<ItemInput> Items { get; set; } = new();
    }

    // ---- InventoryAdmin changing an Ordered order: the complete list of lines it should have afterwards.
    // Lines left out are removed; lines already on the order keep their locked price. The supplier can't change.
    public class Update
    {
        [MinLength(1)]
        public List<ItemInput> Items { get; set; } = new();
    }

    // ---- Order list row.
    public class ListItem
    {
        public int PurchaseOrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    // ---- One order with its lines.
    public class Details : ListItem
    {
        public List<ItemDetails> Items { get; set; } = new();
    }

    // ---- One line of an order. UnitPrice is the price locked when the line was added.
    public class ItemDetails
    {
        public int OrderItemId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public int QuantityOrdered { get; set; }

        // Worked out from this order's StockIn transactions (there is no received column on the line).
        public int QuantityReceived { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
    }

    // ---- Reorder suggestions for one supplier. Only a suggestion: no order is created.
    public class SupplierSuggestion
    {
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public List<SuggestionItem> Items { get; set; } = new();
    }

    // ---- Reorder suggestions page: one row per product whose total stock is below the product's reorder level.
    public class ReorderProduct
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;

        // The product's total stock over all its suppliers, and the product's own reorder level.
        public int AvailableQuantity { get; set; }
        public int ReorderLevel { get; set; }
        public bool IsLow => AvailableQuantity < ReorderLevel;

        // Every active offer of the product (active supplier), preferred first: the suppliers it can be ordered from.
        public List<ReorderOffer> Offers { get; set; } = new();
    }

    public class ReorderOffer
    {
        public int ProductSupplierId { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }
        public int QuantityInStock { get; set; }

        // For the product: (product reorder level x 2) - total stock, never below 1.
        public int SuggestedQuantity { get; set; }
    }

    // ---- An offer of this supplier for a product whose total stock is below the product reorder level.
    public class SuggestionItem
    {
        public int ProductSupplierId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }
        // Stock bought from this supplier, and the product's reorder level.
        public int AvailableQuantity { get; set; }
        public int ReorderLevel { get; set; }

        // The product's total stock over all its suppliers.
        public int ProductAvailableQuantity { get; set; }

        // For the product: (product reorder level x 2) - product total stock, never below 1.
        public int SuggestedQuantity { get; set; }
    }
}
