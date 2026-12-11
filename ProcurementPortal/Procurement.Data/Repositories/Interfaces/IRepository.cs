using System.Linq.Expressions;

namespace Procurement.Data.Repositories.Interfaces;

// Basic data access shared by every repository.
// Nothing is written to the database until IUnitOfWork.SaveChangesAsync is called.
public interface IRepository<T> where T : class
{
    // Tracked: changes to the returned entity are saved by SaveChangesAsync.
    Task<T?> GetByIdAsync(int id);

    // Read-only (not tracked).
    Task<List<T>> GetAllAsync();
    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null);

    Task AddAsync(T entity);
    Task AddRangeAsync(IEnumerable<T> entities);

    // No Update: load the entity with GetByIdAsync (tracked), change its properties, then call
    // IUnitOfWork.SaveChangesAsync. EF writes only the columns that changed.
    // No Remove: the application never deletes rows. Records are deactivated (IsActive = false) instead.
}
