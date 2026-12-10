using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

// One product line in a purchase order.
public class PurchaseOrderItem
{
    [Key]
    public int OrderItemId { get; set; }

    public int PurchaseOrderId { get; set; }
    [ForeignKey(nameof(PurchaseOrderId))]
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public int ProductId { get; set; }
    [ForeignKey(nameof(ProductId))]
    public Product Product { get; set; } = null!;

    public int QuantityOrdered { get; set; }

    // Units delivered so far; less than QuantityOrdered means a partial delivery.
    public int QuantityReceived { get; set; } = 0;

    // Agreed price per unit (taken from ProductSupplier.SupplierPrice when ordering).
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    // QuantityOrdered × UnitPrice.
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPrice { get; set; }
}
