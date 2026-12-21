using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class SupplierRepository : Repository<Supplier>, ISupplierRepository
{
    public SupplierRepository(AppDbContext context)
        : base(context) { }

    public override Task<List<Supplier>> GetAllAsync() =>
        DbSet.AsNoTracking().OrderBy(s => s.SupplierName).ToListAsync();

    public Task<List<Supplier>> GetActiveAsync() =>
        DbSet.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SupplierName).ToListAsync();

    public Task<PagedResult<Supplier>> GetPagedAsync(PageQuery page, string? search = null, bool? isActive = null)
    {
        var query = DbSet.AsNoTracking().AsQueryable();
        if (isActive.HasValue)
            query = query.Where(s => s.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.SupplierName.Contains(term)
                || (s.ContactPerson != null && s.ContactPerson.Contains(term))
                || (s.Email != null && s.Email.Contains(term))
            );
        }
        return query
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.SupplierName)
            .ThenBy(s => s.SupplierId)
            .ToPagedResultAsync(page);
    }

    public Task<Supplier?> GetWithProductsAsync(int supplierId) =>
        DbSet
            .Include(s => s.ProductSuppliers)
            .ThenInclude(ps => ps.Product)
            .FirstOrDefaultAsync(s => s.SupplierId == supplierId);

    public Task<bool> NameExistsAsync(string supplierName, int? excludeSupplierId = null) =>
        DbSet.AnyAsync(s => s.SupplierName == supplierName && s.SupplierId != excludeSupplierId);
}
