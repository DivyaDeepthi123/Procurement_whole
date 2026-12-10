using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;

namespace Procurement.Data.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly AppDbContext Context;
    protected readonly DbSet<T> DbSet;

    public Repository(AppDbContext context)
    {
        Context = context;
        DbSet = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id) => await DbSet.FindAsync(id);

    public virtual Task<List<T>> GetAllAsync() => DbSet.AsNoTracking().ToListAsync();

    public virtual Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        DbSet.AsNoTracking().Where(predicate).ToListAsync();

    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate) => DbSet.AnyAsync(predicate);

    public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null) =>
        predicate is null ? DbSet.CountAsync() : DbSet.CountAsync(predicate);

    public async Task AddAsync(T entity) => await DbSet.AddAsync(entity);

    public Task AddRangeAsync(IEnumerable<T> entities) => DbSet.AddRangeAsync(entities);

    public void Update(T entity) => DbSet.Update(entity);

    public void Remove(T entity) => DbSet.Remove(entity);
}
