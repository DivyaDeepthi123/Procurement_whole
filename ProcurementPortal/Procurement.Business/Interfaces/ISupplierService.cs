using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// InventoryAdmin only. actorId comes from the logged-in user's claims.
// Actions return a ServiceResult; queries return data and throw KeyNotFoundException when not found.
// Not logged in / not allowed throws UnauthorizedAccessException. Suppliers are never deleted.
public interface ISupplierService
{
    // Data = the new SupplierId.
    Task<ServiceResult<int>> CreateSupplierAsync(int actorId, SupplierDto.Create dto);

    // Name, contact person, email, phone and address. Allowed on inactive suppliers.
    Task<ServiceResult> UpdateSupplierAsync(int actorId, int supplierId, SupplierDto.Update dto);

    Task<ServiceResult> DeactivateSupplierAsync(int actorId, int supplierId);
    Task<ServiceResult> ReactivateSupplierAsync(int actorId, int supplierId);

    // search matches name, contact person or email. isActive null = all.
    Task<List<SupplierDto.ListItem>> GetSuppliersAsync(int actorId, string? search = null, bool? isActive = null);

    // With the products it offers (active and inactive offers).
    Task<SupplierDto.Details> GetSupplierByIdAsync(int actorId, int supplierId);

    // One page of suppliers, filtered and counted in the database.
    Task<PagedResult<SupplierDto.ListItem>> GetSuppliersPageAsync(int actorId, PageQuery page,
        string? search = null, bool? isActive = null);
}
