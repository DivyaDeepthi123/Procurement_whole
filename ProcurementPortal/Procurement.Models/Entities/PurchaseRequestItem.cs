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
    public Product Product { get; set; } = null!;

    public int Quantity { get; set; }

    // Units issued to the employee so far; less than Quantity means partially fulfilled.
    public int QuantityIssued { get; set; } = 0;

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPrice { get; set; }
}
