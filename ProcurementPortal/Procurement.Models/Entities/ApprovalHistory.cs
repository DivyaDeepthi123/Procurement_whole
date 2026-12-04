using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Procurement.Models.Enums;

namespace Procurement.Models.Entities;

public class ApprovalHistory
{
    [Key]
    public int ApprovalId { get; set; }

    public int RequestId { get; set; }

    [ForeignKey(nameof(RequestId))]
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public int ApproverId { get; set; }

    [ForeignKey(nameof(ApproverId))]
    public User Approver { get; set; } = null!;

    public ApprovalAction Action { get; set; }

    [MaxLength(500)]
    public string? Comments { get; set; }

    public DateTime ActionDate { get; set; }
}
