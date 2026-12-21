using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

public class InventoryTransaction
{
    [Key]
    public int TransactionId { get; set; }

    public int ProductId { get; set; }
    [ForeignKey(nameof(ProductId))]
    public Product Product { get; set; } = null!;

    // "StockIn" or "StockOut".
    public string TransactionType { get; set; } = string.Empty;

    // The supplier offer whose stock moved (null on movements recorded before stock was kept per supplier).
    public int? ProductSupplierId { get; set; }
    [ForeignKey(nameof(ProductSupplierId))]
    public ProductSupplier? ProductSupplier { get; set; }

    public int Quantity { get; set; }

    // Stock before this transaction. Stock after = PreviousQuantity + Quantity (StockIn) or - Quantity (StockOut).
    public int PreviousQuantity { get; set; }

    // The purchase order whose goods were received (required for StockIn; null for StockOut).
    public int? PurchaseOrderId { get; set; }
    [ForeignKey(nameof(PurchaseOrderId))]
    public PurchaseOrder? PurchaseOrder { get; set; }

    // The purchase request the stock was issued for on approval (required for StockOut; null for StockIn).
    public int? PurchaseRequestId { get; set; }
    [ForeignKey(nameof(PurchaseRequestId))]
    public PurchaseRequest? PurchaseRequest { get; set; }

    // Reason for the stock change (e.g. "Received from Acme on PO-2026-0001", "Issued to Ravi on approval of PR-2026-0003").
    [MaxLength(300)]
    public string? Remarks { get; set; }

    public int PerformedBy { get; set; }

    [ForeignKey(nameof(PerformedBy))]
    public User PerformedByUser { get; set; } = null!;

    public DateTime TransactionDate { get; set; }
}
