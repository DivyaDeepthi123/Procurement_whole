using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Repositories.Interfaces;

// Stock movements. Add them together with the Product.AvailableQuantity change and save both in one
// IUnitOfWork.SaveChangesAsync, so the stock and its history never disagree.
public interface IInventoryTransactionRepository : IRepository<InventoryTransaction>
{
    // Stock history of one product, newest first, with PerformedByUser.
    Task<List<InventoryTransaction>> GetByProductAsync(int productId);

    // All movements, newest first, with Product and PerformedByUser. Optional filters.
    Task<List<InventoryTransaction>> GetFilteredAsync(TransactionType? type = null, DateTime? from = null, DateTime? to = null);

    Task<List<InventoryTransaction>> GetByPurchaseOrderAsync(int purchaseOrderId);
    Task<List<InventoryTransaction>> GetByPurchaseRequestAsync(int purchaseRequestId);
}
