using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface IPurchaseOrderRepository : IRepository<PurchaseOrder>
{
    // Tracked. Includes Supplier, CreatedByUser and Items (each with Product).
    Task<PurchaseOrder?> GetWithDetailsAsync(int purchaseOrderId);

    // With Supplier and CreatedByUser, newest first. Optional filters; from / to apply to CreatedAt.
    Task<List<PurchaseOrder>> GetAllWithSupplierAsync(string? status = null, int? supplierId = null,
        DateTime? from = null, DateTime? to = null);

    // Moves an order from one status to another only if it still has fromStatus, as ONE SQL statement
    // (also sets UpdatedAt). Returns false if its status had already changed. Inside a transaction it also
    // locks the order row until commit. Written straight to the database: a tracked copy is not updated.
    Task<bool> TryChangeStatusAsync(int purchaseOrderId, string fromStatus, string toStatus, DateTime updatedAt);

    // Ordered (not yet fulfilled or cancelled) orders: goods still to be received.
    Task<List<PurchaseOrder>> GetOpenOrdersAsync();

    // Highest number for the prefix (e.g. "PO-2026-0007"), or null. Used to generate the next one.
    Task<string?> GetLatestOrderNumberAsync(string prefix);

    // One page, with Supplier and CreatedByUser, newest first. "search" matches the order number or supplier name.
    Task<PagedResult<PurchaseOrder>> GetPagedAsync(PageQuery page, string? status = null, int? supplierId = null,
        DateTime? from = null, DateTime? to = null, string? search = null);
}
