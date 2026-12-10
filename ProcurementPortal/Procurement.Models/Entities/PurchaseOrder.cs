using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Procurement.Models.Enums;

namespace Procurement.Models.Entities;

// An order placed by the company with a supplier.
public class PurchaseOrder
{
    [Key]
    public int PurchaseOrderId { get; set; }

    // Readable order number, e.g. "PO-2026-0001".
    [Required, MaxLength(50)]
    public string OrderNumber { get; set; } = string.Empty;

    public int SupplierId { get; set; }
    [ForeignKey(nameof(SupplierId))]
    public Supplier Supplier { get; set; } = null!;

    // Sum of Items' TotalPrice.
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Ordered;

    // Procurement user who created the order.
    public int CreatedBy { get; set; }

    [ForeignKey(nameof(CreatedBy))]
    public User CreatedByUser { get; set; } = null!;

    // When the order was created; since orders start as Ordered, this is also the order date.
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<PurchaseOrderItem> Items { get; set; } = new List<PurchaseOrderItem>();

    // Stock-in transactions recorded when this order's goods were received.
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
}
