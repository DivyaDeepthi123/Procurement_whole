using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Procurement.Models.Enums;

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
    // Date when the request was raised.
    public DateTime RequestDate { get; set; }

    // Date by which the employee needs the items delivered.
    public DateOnly RequiredDate { get; set; }

    // Expected cost of the request: sum of Items' TotalPrice (Quantity × UnitPrice).
    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedTotal { get; set; }

    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    [MaxLength(500)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<PurchaseRequestItem> Items { get; set; } = new List<PurchaseRequestItem>();
    public ICollection<ApprovalHistory> ApprovalHistory { get; set; } = new List<ApprovalHistory>();

    // Stock-out transactions recorded when items were issued for this request.
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
}
