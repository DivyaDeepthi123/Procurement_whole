using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class SupplierRepository : Repository<Supplier>, ISupplierRepository
{
    public SupplierRepository(AppDbContext context) : base(context) { }

    public override Task<List<Supplier>> GetAllAsync() =>
        DbSet.AsNoTracking().OrderBy(s => s.SupplierName).ToListAsync();

    public Task<List<Supplier>> GetActiveAsync() =>
        DbSet.AsNoTracking()
             .Where(s => s.IsActive)
             .OrderBy(s => s.SupplierName)
             .ToListAsync();

    public Task<Supplier?> GetWithProductsAsync(int supplierId) =>
        DbSet.Include(s => s.ProductSuppliers)
                .ThenInclude(ps => ps.Product)
             .FirstOrDefaultAsync(s => s.SupplierId == supplierId);

    public Task<bool> NameExistsAsync(string supplierName, int? excludeSupplierId = null) =>
        DbSet.AnyAsync(s => s.SupplierName == supplierName && s.SupplierId != excludeSupplierId);
}
