using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// All data passed in and out of ISupplierService.
public static class SupplierDto
{
    // ---- InventoryAdmin creating a supplier.
    public class Create
    {
        [Required, MaxLength(150)]
        public string SupplierName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ContactPerson { get; set; }

        [MaxLength(150), EmailAddress]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(300)]
        public string? Address { get; set; }
    }

    // ---- InventoryAdmin editing a supplier's descriptive columns.
    // Id, CreatedAt and IsActive are never changed here.
    public class Update
    {
        [Required, MaxLength(150)]
        public string SupplierName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ContactPerson { get; set; }

        [MaxLength(150), EmailAddress]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(300)]
        public string? Address { get; set; }
    }

    // ---- Supplier list row.
    public class ListItem
    {
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? ContactPerson { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; }
    }

    // ---- One supplier with the products it offers.
    public class Details : ListItem
    {
        public string? Address { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<ProductOffer> Products { get; set; } = new();
    }

    // ---- One product offered by the supplier.
    public class ProductOffer
    {
        public int ProductSupplierId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public bool ProductIsActive { get; set; }
        public decimal SupplierPrice { get; set; }
        public bool IsPreferred { get; set; }
        public bool IsActive { get; set; }
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
    }
}
