using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// actorId is always the logged-in user's id (from their claims), never a value from the request.
// All permission checks are done here. Failures throw:
//   UnauthorizedAccessException - not allowed / not logged in / wrong login
//   KeyNotFoundException        - user not found
//   InvalidOperationException   - a business rule was broken (message can be shown to the user)
//   ArgumentException           - invalid input
public interface IUserService
{
    // ---- Login (no actor yet). Username or email + password. Wrong login or a deactivated account
    // throws UnauthorizedAccessException with a message that can be shown.
    Task<UserDto.Response> LoginAsync(string usernameOrEmail, string password);

    // ---- Every user
    // Checks the current password, saves the new one and clears MustChangePassword.
    // Wrong current password or a weak new one throws ArgumentException.
    Task<UserDto.Response> ChangePasswordAsync(int actorId, string currentPassword, string newPassword);

    Task<UserDto.Response> GetMyProfileAsync(int actorId);
    Task<UserDto.Response> UpdateMyProfileAsync(int actorId, UserDto.UpdateDTO dto);

    // ---- Manager
    // Employees whose ManagerId is the actor (active and inactive).
    Task<List<UserDto.Response>> GetMyTeamAsync(int actorId);
    Task<UserDto.Response> UpdateTeamMemberAsync(int actorId, int targetId, UserDto.UpdateDTO dto);

    // ---- SystemAdmin
    // Generates the username and a random temporary password and returns them for the admin.
    Task<UserDto.Created> CreateUserAsync(int actorId, UserDto.Save dto);
    Task<List<UserDto.Response>> GetAllUsersAsync(
        int actorId,
        string? search = null,
        int? roleId = null,
        bool? isActive = null
    );
    Task<UserDto.Response> GetUserByIdAsync(int actorId, int targetId);
    Task<UserDto.Response> UpdateUserAsync(int actorId, int targetId, UserDto.Save dto);

    // ---- Manager (their own Employees) and SystemAdmin (any Manager, Employee or InventoryAdmin).
    // Soft delete only: sets IsActive. Nobody can deactivate themselves or a SystemAdmin.
    Task DeactivateUserAsync(int actorId, int targetId);
    Task ReactivateUserAsync(int actorId, int targetId);

    // ---- SystemAdmin: move employees to an active Manager (e.g. after their manager was deactivated).
    // Moves every Employee reporting to fromManagerId (active and inactive) and returns how many moved.
    Task<int> ReassignTeamAsync(int actorId, int fromManagerId, int toManagerId);

    // One Employee to an active Manager.
    Task<UserDto.Response> AssignManagerAsync(int actorId, int employeeId, int managerId);

    // One page of users (SystemAdmin), filtered and counted in the database.
    Task<PagedResult<UserDto.Response>> GetUsersPageAsync(
        int actorId,
        PageQuery page,
        string? search = null,
        int? roleId = null,
        bool? isActive = null
    );
}
