using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

public class ProductSupplier
{
    [Key]
    public int ProductSupplierId { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal SupplierPrice { get; set; }

    public bool IsPreferred { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
}
