namespace Procurement.Models.DTOs;

// All data passed in and out of IStockService.
public static class StockDto
{
    // ---- A product whose total stock is below its reorder level, with the supplier to order from.
    public class ReorderItem
    {
        public int ProductSupplierId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }

        // The product's total stock and the product's own reorder level (low stock is decided per product).
        // The supplier fields are the product's preferred (or cheapest) supplier, to order from.
        public int AvailableQuantity { get; set; }
        public int ReorderLevel { get; set; }

        // The product's total stock over all its suppliers (Products.AvailableQuantity).
        public int ProductAvailableQuantity { get; set; }
    }

    // ---- One stock movement.
    public class TransactionItem
    {
        public int TransactionId { get; set; }
        public DateTime TransactionDate { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;

        // The supplier whose stock moved (null on movements recorded before stock was kept per supplier).
        public int? ProductSupplierId { get; set; }
        public string? SupplierName { get; set; }

        // "StockIn" or "StockOut".
        public string TransactionType { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int PreviousQuantity { get; set; }
        public int NewQuantity { get; set; }
        public int? PurchaseOrderId { get; set; }
        public int? PurchaseRequestId { get; set; }
        public string? Remarks { get; set; }
        public string PerformedByName { get; set; } = string.Empty;

    }
}
