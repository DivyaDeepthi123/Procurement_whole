using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<List<Supplier>> GetActiveAsync();

    // Includes the supplier's offers (ProductSuppliers) with their Product.
    Task<Supplier?> GetWithProductsAsync(int supplierId);

    Task<bool> NameExistsAsync(string supplierName, int? excludeSupplierId = null);

    // One page, filtered (name, contact person or email) and counted in the database. Active first, then by name.
    Task<PagedResult<Supplier>> GetPagedAsync(PageQuery page, string? search = null, bool? isActive = null);
}
