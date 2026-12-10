using Microsoft.EntityFrameworkCore;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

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

    public Task<List<User>> GetDirectReportsAsync(int managerId) =>
        DbSet.AsNoTracking()
             .Include(u => u.Role)
             .Where(u => u.ManagerId == managerId)
             .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
             .ToListAsync();

    public Task<List<User>> GetActiveByRoleAsync(RoleName role)
    {
        var roleId = AppDbContext.RoleIdOf(role);
        return DbSet.AsNoTracking()
                    .Where(u => u.RoleId == roleId && u.IsActive)
                    .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                    .ToListAsync();
    }
}
