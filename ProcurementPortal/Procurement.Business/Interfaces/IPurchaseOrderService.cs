using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// Orders placed with suppliers. InventoryAdmin only.
// actorId is always the logged-in user's id (from their claims), never a value from the request;
// it is saved as the order's CreatedBy and as PerformedBy on stock transactions.
//   Actions return a ServiceResult: Success plus a short message that can be shown to the user.
//   Queries return the data and throw KeyNotFoundException when the order doesn't exist.
//   Not logged in / not an InventoryAdmin always throws UnauthorizedAccessException.
// Allowed status changes: Ordered -> Fulfilled (receive) and Ordered -> Cancelled.
// Stock is held per product (Products.AvailableQuantity), not per supplier offer.
public interface IPurchaseOrderService
{
    // Prices are copied from the supplier's offers now and stay locked. Data = the new PurchaseOrderId.
    Task<ServiceResult<int>> CreatePurchaseOrderAsync(int actorId, PurchaseOrderDto.Create dto);

    // Only while Ordered. dto.Items is the complete new list of lines; the supplier can't change.
    Task<ServiceResult> UpdatePurchaseOrderAsync(int actorId, int purchaseOrderId, PurchaseOrderDto.Update dto);

    // Only while Ordered.
    Task<ServiceResult> CancelPurchaseOrderAsync(int actorId, int purchaseOrderId);

    // Only while Ordered. In one database transaction: adds what is still due on every line to stock with a
    // StockIn transaction each, and marks the order Fulfilled. All or nothing.
    Task<ServiceResult> ReceivePurchaseOrderAsync(int actorId, int purchaseOrderId);

    // Newest first. from / to are dates on CreatedAt (to includes that whole day).
    // Throws ArgumentException if from is after to.
    Task<List<PurchaseOrderDto.ListItem>> GetPurchaseOrdersAsync(
        int actorId,
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null
    );

    Task<PurchaseOrderDto.Details> GetPurchaseOrderByIdAsync(int actorId, int purchaseOrderId);

    // Products below their reorder level, grouped by each active supplier that offers them.
    Task<List<PurchaseOrderDto.SupplierSuggestion>> GetReorderSuggestionsAsync(int actorId);

    // Products to order, each with every active offer it can be ordered from.
    // onlyLow: only products whose total stock is below their reorder level (Low stock page);
    // otherwise every active product (New order page).
    Task<List<PurchaseOrderDto.ReorderProduct>> GetReorderProductsAsync(int actorId, bool onlyLow = true);

    // One page of purchase orders, filtered and counted in the database. search matches the order number or supplier.
    Task<PagedResult<PurchaseOrderDto.ListItem>> GetPurchaseOrdersPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    );
}
