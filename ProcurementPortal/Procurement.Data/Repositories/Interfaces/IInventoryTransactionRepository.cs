using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

// Stock movements. Add them together with the Product.AvailableQuantity change and save both in one
// IUnitOfWork.SaveChangesAsync, so the stock and its history never disagree.
public interface IInventoryTransactionRepository : IRepository<InventoryTransaction>
{
    // Stock history of one product, newest first, with PerformedByUser.
    Task<List<InventoryTransaction>> GetByProductAsync(int productId);

    // All movements, newest first, with Product and PerformedByUser. Optional filters.
    Task<List<InventoryTransaction>> GetFilteredAsync(
        string? type = null,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null
    );

    Task<List<InventoryTransaction>> GetByPurchaseOrderAsync(int purchaseOrderId);
    Task<List<InventoryTransaction>> GetByPurchaseRequestAsync(int purchaseRequestId);

    // One page, with Product, ProductSupplier.Supplier and PerformedByUser, newest first. "search" matches the
    // product name or SKU, or the remarks.
    Task<PagedResult<InventoryTransaction>> GetPagedAsync(
        PageQuery page,
        string? type = null,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null,
        string? search = null
    );
}
