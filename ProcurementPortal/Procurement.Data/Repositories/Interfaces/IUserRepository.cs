using Procurement.Models.Entities;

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

    // One page, with Role and Manager, filtered (name, username or email; role; active) and counted in the
    // database. System admins first, then active users, then by first and last name.
    Task<Procurement.Models.DTOs.PagedResult<User>> GetPagedAsync(Procurement.Models.DTOs.PageQuery page,
        string? search = null, int? roleId = null, bool? isActive = null);

    Task<List<User>> GetDirectReportsAsync(int managerId);
    Task<List<User>> GetActiveByRoleAsync(string role);
}
