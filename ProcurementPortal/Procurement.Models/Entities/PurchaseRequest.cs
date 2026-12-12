using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

public class PurchaseRequest
{
    [Key]
    public int RequestId { get; set; }

    [Required, MaxLength(50)]
    public string RequestNumber { get; set; } = string.Empty;

    public int EmployeeId { get; set; }

    [ForeignKey(nameof(EmployeeId))]
    public User Employee { get; set; } = null!;

    // Date by which the employee needs the items delivered.
    public DateOnly RequiredDate { get; set; }

    // Expected cost of the request: sum of Items' TotalPrice (Quantity × UnitPrice).
    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedTotal { get; set; }

    // "Pending", "Approved", "Rejected" or "Cancelled".
    public string Status { get; set; } = "Pending";

    // Manager who approved or rejected the request (the employee's ManagerId). Null while Pending.
    public int? ApproverId { get; set; }

    [ForeignKey(nameof(ApproverId))]
    public User? Approver { get; set; }

    // Approver's reason or notes, e.g. why it was rejected.
    [MaxLength(500)]
    public string? ApprovalComments { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<PurchaseRequestItem> Items { get; set; } = new List<PurchaseRequestItem>();

    // Stock-out transactions recorded when items were issued for this request.
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
}
