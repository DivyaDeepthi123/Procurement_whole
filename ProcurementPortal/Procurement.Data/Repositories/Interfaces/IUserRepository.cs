using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Repositories.Interfaces;

public interface IUserRepository : IRepository<User>
{
    // For login: includes Role. Tracked, so the caller can update the password.
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByUsernameAsync(string username);

    Task<bool> EmailExistsAsync(string email, int? excludeUserId = null);
    Task<bool> UsernameExistsAsync(string username, int? excludeUserId = null);

    // Includes Role and Manager.
    Task<User?> GetWithDetailsAsync(int userId);

    // All users with Role and Manager, for the admin user list.
    Task<List<User>> GetAllWithDetailsAsync();

    Task<List<User>> GetDirectReportsAsync(int managerId);
    Task<List<User>> GetActiveByRoleAsync(RoleName role);
}
