using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

// A supplier's offer for a product. (ProductId, SupplierId) is unique: one offer per supplier per product.
public class ProductSupplier
{
    [Key]
    public int ProductSupplierId { get; set; }

    public int ProductId { get; set; }
    [ForeignKey(nameof(ProductId))]
    public Product Product { get; set; } = null!;

    public int SupplierId { get; set; }
    [ForeignKey(nameof(SupplierId))]
    public Supplier Supplier { get; set; } = null!;

    // Price per unit offered by the supplier; shown to employees when they raise a request.
    [Column(TypeName = "decimal(18,2)")]
    public decimal SupplierPrice { get; set; }

    public bool IsPreferred { get; set; } = false;

    // Units in stock that were bought from this supplier. Products.AvailableQuantity is the sum over the
    // product's offers; both are changed together by every stock movement.
    public int QuantityInStock { get; set; } = 0;

    // This offer is "low" (shown in the reorder list and suggestions) when QuantityInStock is below it.
    public int ReorderLevel { get; set; } = 10;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    // Request lines that chose this offer.
    public ICollection<PurchaseRequestItem> PurchaseRequestItems { get; set; } = new List<PurchaseRequestItem>();

    // Stock movements of this offer's stock.
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
}
