using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// All data passed in and out of IPurchaseRequestService.
// Status values (plain text): "Pending", "Approved" (goods issued from stock on approval), "Rejected", "Cancelled".
// "Delivered" only appears on requests from before approval issued the stock.
public static class PurchaseRequestDto
{
    // ---- One line the employee picks from the catalog: a supplier offer and a quantity.
    public class ItemInput
    {
        [Required]
        public int ProductSupplierId { get; set; }

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }
    }

    // ---- Employee raising a request.
    // Prices are not posted: they are copied from the supplier offer when the request is saved.
    public class Create
    {
        [Required]
        public DateOnly RequiredDate { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        [MinLength(1)]
        public List<ItemInput> Items { get; set; } = new();
    }

    // ---- Employee changing a Pending request: the full list of lines it should have afterwards.
    // Lines left out are removed; lines already on the request keep their locked price.
    public class Update
    {
        [MinLength(1)]
        public List<ItemInput> Items { get; set; } = new();

        // New description. Left out (null): the description stays as it is. Empty: the description is removed.
        [MaxLength(500)]
        public string? Description { get; set; }
    }

    // ---- Request list row.
    public class ListItem
    {
        public int RequestId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateOnly RequiredDate { get; set; }
        public decimal EstimatedTotal { get; set; }
        public string? ApproverName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // ---- One request with its lines.
    public class Details : ListItem
    {
        public string? Description { get; set; }
        public string? ApprovalComments { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<ItemDetails> Items { get; set; } = new();
    }

    // ---- One line of a request. UnitPrice is the price locked when the line was added.
    public class ItemDetails
    {
        public int RequestItemId { get; set; }
        public int ProductSupplierId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int QuantityIssued { get; set; }
        public decimal UnitPrice { get; set; }

        // Quantity x UnitPrice (PurchaseRequestItems.TotalPrice).
        public decimal TotalPrice { get; set; }
    }
}
