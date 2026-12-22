using System.ComponentModel.DataAnnotations;
using Procurement.Models.Entities;

namespace Procurement.Models.DTOs;

// All data passed in and out of IUserService.
// Each nested type has its own validation rules, so a form only validates the fields it posts.
public static class UserDto
{
    // ---- A user updating their own profile, or a Manager editing a team member.
    public class UpdateDTO
    {
        [Required, MaxLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(150), EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    // ---- SystemAdmin creating or editing a user.
    // Username, password and IsActive are never set here.
    public class Save : UpdateDTO
    {
        // RoleId: 2 = InventoryAdmin, 3 = Manager, 4 = Employee. (1 = SystemAdmin can't be created
        // and the SystemAdmin's own role can't change.)
        [Required]
        public int RoleId { get; set; }

        // Required for an Employee (an active Manager).
        // Ignored for a Manager / InventoryAdmin: they are assigned to the SystemAdmin.
        public int? ManagerId { get; set; }
    }

    // ---- A user as returned to the UI. Never contains the password hash.
    public class Response
    {
        public int UserId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string FullName => $"{FirstName} {LastName}";
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }

        // An Employee without an active Manager: shown as "Needs manager" until reassigned. Either their
        // manager is deactivated (ManagerName is that manager), or the manager was reactivated without
        // them and they are parked on the SystemAdmin (ManagerName is null).
        public bool NeedsManager { get; set; }
        public bool IsActive { get; set; }

        // True while the user still has the temporary password: send them to Change Password.
        public bool MustChangePassword { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public static Response From(User user, string? managerName = null)
        {
            var isEmployee = user.Role?.RoleName == "Employee";
            // Only the SystemAdmin has no manager of their own, so an Employee whose manager has no
            // ManagerId is parked on the SystemAdmin. Needs Manager loaded.
            var parked = isEmployee && user.Manager is { ManagerId: null };
            var managerInactive = isEmployee && user.Manager is { IsActive: false };
            return new()
            {
                UserId = user.UserId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Username = user.Username,
                Email = user.Email,
                RoleId = user.RoleId,
                RoleName = user.Role?.RoleName ?? string.Empty,  // needs Role loaded
                ManagerId = user.ManagerId,
                ManagerName = parked ? null : managerName ?? user.Manager?.FullName,
                NeedsManager = parked || managerInactive,
                IsActive = user.IsActive,
                MustChangePassword = user.MustChangePassword,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt
            };
        }
    }

    // ---- Shown to the SystemAdmin once, right after creating a user, so they can pass the login on.
    // The password is stored only as a hash and can't be shown again.
    public class Created : Response
    {
        public string TemporaryPassword { get; set; } = string.Empty;
    }
}
