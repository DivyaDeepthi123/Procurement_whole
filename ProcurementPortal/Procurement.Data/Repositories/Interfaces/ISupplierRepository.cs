using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<List<Supplier>> GetActiveAsync();

    // Includes the supplier's offers (ProductSuppliers) with their Product.
    Task<Supplier?> GetWithProductsAsync(int supplierId);

    Task<bool> NameExistsAsync(string supplierName, int? excludeSupplierId = null);
}
