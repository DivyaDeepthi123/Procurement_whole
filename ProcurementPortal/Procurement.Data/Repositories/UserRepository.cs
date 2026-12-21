using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(AppDbContext context) : base(context) { }

    public Task<User?> GetByEmailAsync(string email) =>
        DbSet.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);

    public Task<User?> GetByUsernameAsync(string username) =>
        DbSet.Include(u => u.Role).FirstOrDefaultAsync(u => u.Username == username);

    public Task<bool> EmailExistsAsync(string email, int? excludeUserId = null) =>
        DbSet.AnyAsync(u => u.Email == email && u.UserId != excludeUserId);

    public Task<bool> UsernameExistsAsync(string username, int? excludeUserId = null) =>
        DbSet.AnyAsync(u => u.Username == username && u.UserId != excludeUserId);

    public Task<User?> GetWithDetailsAsync(int userId) =>
        DbSet.Include(u => u.Role)
             .Include(u => u.Manager)
             .FirstOrDefaultAsync(u => u.UserId == userId);

    public Task<List<User>> GetAllWithDetailsAsync() =>
        DbSet.AsNoTracking()
             .Include(u => u.Role)
             .Include(u => u.Manager)
             .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
             .ToListAsync();

    public Task<Procurement.Models.DTOs.PagedResult<User>> GetPagedAsync(Procurement.Models.DTOs.PageQuery page,
        string? search = null, int? roleId = null, bool? isActive = null)
    {
        var query = DbSet.AsNoTracking().Include(u => u.Role).Include(u => u.Manager).AsQueryable();
        if (roleId.HasValue)
            query = query.Where(u => u.RoleId == roleId.Value);
        if (isActive.HasValue)
            query = query.Where(u => u.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => (u.FirstName + " " + u.LastName).Contains(term)
                                     || u.Username.Contains(term)
                                     || u.Email.Contains(term));
        }
        return query.OrderBy(u => u.Role.RoleName == "SystemAdmin" ? 0 : 1)
                    .ThenByDescending(u => u.IsActive)
                    .ThenBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.UserId)
                    .ToPagedResultAsync(page);
    }

    public Task<List<User>> GetDirectReportsAsync(int managerId) =>
        DbSet.AsNoTracking()
             .Include(u => u.Role)
             .Where(u => u.ManagerId == managerId)
             .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
             .ToListAsync();

    // role is a role name, e.g. "Manager".
    public Task<List<User>> GetActiveByRoleAsync(string role) =>
        DbSet.AsNoTracking()
             .Include(u => u.Role)
             .Where(u => u.Role.RoleName == role && u.IsActive)
             .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
             .ToListAsync();
}
