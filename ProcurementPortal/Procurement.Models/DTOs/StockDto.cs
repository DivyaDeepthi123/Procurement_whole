using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// All data passed in and out of IStockService.
public static class StockDto
{
    // ---- Goods received from a supplier.
    // The database requires every StockIn to name the purchase order it was received against.
    public class StockIn
    {
        [Required]
        public int PurchaseOrderId { get; set; }

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        [MaxLength(300)]
        public string? Remarks { get; set; }
    }

    // ---- A supplier offer whose product is below its reorder level.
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

        // Product-level values (Products.AvailableQuantity / ReorderLevel).
        public int AvailableQuantity { get; set; }
        public int ReorderLevel { get; set; }
    }

    // ---- One stock movement.
    public class TransactionItem
    {
        public int TransactionId { get; set; }
        public DateTime TransactionDate { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;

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
