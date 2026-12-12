using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IPurchaseOrderRepository : IRepository<PurchaseOrder>
{
    // Tracked. Includes Supplier, CreatedByUser and Items (each with Product).
    Task<PurchaseOrder?> GetWithDetailsAsync(int purchaseOrderId);

    // With Supplier, newest first. Optional filters.
    Task<List<PurchaseOrder>> GetAllWithSupplierAsync(string? status = null, int? supplierId = null);

    // Ordered (not yet fulfilled or cancelled) orders: goods still to be received.
    Task<List<PurchaseOrder>> GetOpenOrdersAsync();

    // Highest number for the prefix (e.g. "PO-2026-0007"), or null. Used to generate the next one.
    Task<string?> GetLatestOrderNumberAsync(string prefix);
}
