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
    void Update(T entity);

    // Hard delete. Users, products and suppliers should be deactivated (IsActive = false) instead.
    void Remove(T entity);
}
