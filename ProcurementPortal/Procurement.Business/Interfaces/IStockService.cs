using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// InventoryAdmin only. actorId comes from the logged-in user's claims.
// Actions return a ServiceResult; not logged in / not allowed throws UnauthorizedAccessException.
// Read only: stock is changed by purchase orders becoming Fulfilled (StockIn) and purchase requests being
// approved (StockOut), never directly. Stock is kept per supplier offer; Products.AvailableQuantity is the total.
public interface IStockService
{
    // Active products whose total stock is below the product reorder level, with one supplier to order from.
    Task<List<StockDto.ReorderItem>> GetReorderListAsync(int actorId);

    // Newest first. from / to are dates (to includes that whole day). productId null = all products.
    // Throws ArgumentException if from is after to.
    Task<List<StockDto.TransactionItem>> GetTransactionsAsync(
        int actorId,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null
    );

    // One page of the stock history, filtered and counted in the database. type is "StockIn" or "StockOut";
    // search matches the product name or SKU, or the remarks.
    Task<PagedResult<StockDto.TransactionItem>> GetTransactionsPageAsync(
        int actorId,
        PageQuery page,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null,
        string? type = null,
        string? search = null
    );
}
