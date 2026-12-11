using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Business.Interfaces;

public interface IUserService
{
    Task<List<User>> GetAllAsync();
    Task<User?> GetByIdAsync(int userId);

    // Generates the username and a random temporary password and returns them for the admin.
    Task<UserCreatedResponseDto> CreateAsync(UserRequestDto dto);
    Task<bool> UpdateAsync(User user);
    Task<bool> DeactivateAsync(int userId);
}
