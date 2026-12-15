namespace Procurement.Models.DTOs;

// Data returned by IDeliveryService. Requests waiting for delivery use PurchaseRequestDto.ListItem.
public static class DeliveryDto
{
    // ---- A delivered request. DeliveredAt is the request's UpdatedAt (there is no separate delivery date column).
    public class DeliveredRequest : PurchaseRequestDto.ListItem
    {
        public DateTime? DeliveredAt { get; set; }
    }
}
