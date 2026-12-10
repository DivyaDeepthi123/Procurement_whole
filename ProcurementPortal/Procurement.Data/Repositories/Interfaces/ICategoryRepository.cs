using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

public interface ICategoryRepository : IRepository<Category>
{
    Task<bool> NameExistsAsync(string categoryName, int? excludeCategoryId = null);

    // Categories with at least one product can't be deleted (FK is Restrict).
    Task<bool> HasProductsAsync(int categoryId);
}
