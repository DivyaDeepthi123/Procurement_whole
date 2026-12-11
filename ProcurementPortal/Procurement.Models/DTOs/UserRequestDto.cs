using System.ComponentModel.DataAnnotations;
using Procurement.Models.Enums;

namespace Procurement.Models.DTOs;

// Details the SystemAdmin enters to create a user (InventoryAdmin, Manager or Employee).
// Username and a random temporary password are generated and shown to the admin afterwards.
public class UserRequestDto
{
    [Required, MaxLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string LastName { get; set; } = string.Empty;

    [Required, MaxLength(150), EmailAddress]
    public string Email { get; set; } = string.Empty;

    // InventoryAdmin, Manager or Employee.
    [Required]
    public RoleName Role { get; set; }

    // Required for an Employee (their Manager).
    // Leave empty for a Manager / InventoryAdmin: they are assigned to the SystemAdmin.
    public int? ManagerId { get; set; }
}
