using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class CategoryRepository : Repository<Category>, ICategoryRepository
{
    public CategoryRepository(AppDbContext context) : base(context) { }

    public override Task<List<Category>> GetAllAsync() =>
        DbSet.AsNoTracking().OrderBy(c => c.CategoryName).ToListAsync();

    public Task<bool> NameExistsAsync(string categoryName, int? excludeCategoryId = null) =>
        DbSet.AnyAsync(c => c.CategoryName == categoryName && c.CategoryId != excludeCategoryId);

    public Task<bool> HasProductsAsync(int categoryId) =>
        Context.Products.AnyAsync(p => p.CategoryId == categoryId);
}
