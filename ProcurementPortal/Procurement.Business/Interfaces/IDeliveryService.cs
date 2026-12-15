using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// Delivering approved purchase requests from stock. InventoryAdmin only.
// actorId is always the logged-in user's id (from their claims), never a value from the request.
//   Actions return a ServiceResult: Success plus a short message that can be shown to the user.
//   Not logged in / not an InventoryAdmin always throws UnauthorizedAccessException.
// The only status change here: Approved -> Delivered.
// Stock is held per product (Products.AvailableQuantity), not per supplier offer.
public interface IDeliveryService
{
    // Approved requests waiting for delivery, oldest approval first.
    Task<List<PurchaseRequestDto.ListItem>> GetApprovedRequestsAsync(int actorId);

    // In one database transaction: takes every item's quantity out of stock, adds a StockOut transaction
    // per item, and marks the request Delivered. If any item is short, nothing changes.
    Task<ServiceResult> MarkDeliveredAsync(int actorId, int requestId);

    // Newest delivery first. from / to are dates on the delivery time (to includes that whole day).
    // Throws ArgumentException if from is after to.
    Task<List<DeliveryDto.DeliveredRequest>> GetDeliveredRequestsAsync(int actorId, DateTime? from = null, DateTime? to = null);
}
