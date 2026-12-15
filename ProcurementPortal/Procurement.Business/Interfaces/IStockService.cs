using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// InventoryAdmin only. actorId comes from the logged-in user's claims.
// Actions return a ServiceResult; not logged in / not allowed throws UnauthorizedAccessException.
// Stock is held per product (Products.AvailableQuantity), not per supplier offer.
public interface IStockService
{
    // Goods received from the offer's supplier against an Ordered purchase order for that supplier
    // and product. Raises the product's stock and adds a StockIn transaction in one save.
    Task<ServiceResult> RecordStockInAsync(int actorId, int productSupplierId, StockDto.StockIn dto);

    // Active offers (active product and supplier) whose product's stock is below its reorder level.
    Task<List<StockDto.ReorderItem>> GetReorderListAsync(int actorId);

    // Newest first. from / to are dates (to includes that whole day). productId null = all products.
    // Throws ArgumentException if from is after to.
    Task<List<StockDto.TransactionItem>> GetTransactionsAsync(int actorId, DateTime? from = null, DateTime? to = null, int? productId = null);
}
