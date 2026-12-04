using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Procurement.Models.Enums;

namespace Procurement.Models.Entities;

public class InventoryTransaction
{
    [Key]
    public int TransactionId { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public TransactionType TransactionType { get; set; }

    public int Quantity { get; set; }

    public int PreviousQuantity { get; set; }

    public int NewQuantity { get; set; }

    public int? ReferenceId { get; set; }

    [MaxLength(300)]
    public string? Remarks { get; set; }

    public int PerformedBy { get; set; }

    [ForeignKey(nameof(PerformedBy))]
    public User PerformedByUser { get; set; } = null!;

    public DateTime TransactionDate { get; set; }
}
