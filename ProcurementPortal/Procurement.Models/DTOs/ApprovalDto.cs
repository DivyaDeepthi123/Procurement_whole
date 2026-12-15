using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// Data posted to IApprovalService. Requests are returned as PurchaseRequestDto.ListItem / Details.
public static class ApprovalDto
{
    // ---- A manager's approve or reject. Comments are optional to approve, required to reject
    // (the service checks that rule, so the same form works for both buttons).
    public class Decision
    {
        [MaxLength(500)]
        public string? Comments { get; set; }
    }
}
