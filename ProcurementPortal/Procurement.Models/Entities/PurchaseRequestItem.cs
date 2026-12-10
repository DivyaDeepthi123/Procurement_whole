using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

public class PurchaseRequestItem
{
    [Key]
    public int RequestItemId { get; set; }

    public int RequestId { get; set; }

    [ForeignKey(nameof(RequestId))]
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public int ProductId { get; set; }
    [ForeignKey(nameof(ProductId))]
    public Product Product { get; set; } = null!;

    // Supplier whose offer the employee chose for this product.
    public int SupplierId { get; set; }
    [ForeignKey(nameof(SupplierId))]
    public Supplier Supplier { get; set; } = null!;

    // The chosen offer. FK on (ProductId, SupplierId), configured in AppDbContext,
    // so a line can only name a supplier that actually offers the product.
    public ProductSupplier ProductSupplier { get; set; } = null!;

    public int Quantity { get; set; }

    // Units issued to the employee so far; less than Quantity means partially fulfilled.
    public int QuantityIssued { get; set; } = 0;

    // Supplier's offered price (ProductSupplier.SupplierPrice) copied when the request is raised,
    // so later price changes don't alter the request.
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPrice { get; set; }
}
