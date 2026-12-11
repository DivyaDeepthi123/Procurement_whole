using Procurement.Models.Enums;

namespace Procurement.Models.DTOs;

// Shown to the SystemAdmin once, right after a user is created, so they can pass the login on.
// The password is stored only as a hash and can't be shown again.
public class UserCreatedResponseDto
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public RoleName Role { get; set; }
    public string Username { get; set; } = string.Empty;
    public string TemporaryPassword { get; set; } = string.Empty;
}
