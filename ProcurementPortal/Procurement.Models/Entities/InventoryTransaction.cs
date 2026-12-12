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

    public int Quantity { get; set; }

    // Stock before this transaction. Stock after = PreviousQuantity + Quantity (StockIn) or - Quantity (StockOut).
    public int PreviousQuantity { get; set; }

    // Required for StockIn (the purchase order whose goods were received); null otherwise.
    public int? PurchaseOrderId { get; set; }
    [ForeignKey(nameof(PurchaseOrderId))]
    public PurchaseOrder? PurchaseOrder { get; set; }

    // Required for StockOut (the purchase request the stock was issued against); null otherwise.
    public int? PurchaseRequestId { get; set; }
    [ForeignKey(nameof(PurchaseRequestId))]
    public PurchaseRequest? PurchaseRequest { get; set; }

    // Reason for the stock change (e.g. "Delivered by supplier", "Issued to Ravi").
    [MaxLength(300)]
    public string? Remarks { get; set; }

    public int PerformedBy { get; set; }

    [ForeignKey(nameof(PerformedBy))]
    public User PerformedByUser { get; set; } = null!;

    public DateTime TransactionDate { get; set; }
}
