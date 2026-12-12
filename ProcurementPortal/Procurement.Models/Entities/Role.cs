using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.Entities;

public class Role
{
    [Key]
    public int RoleId { get; set; }

    // "SystemAdmin", "InventoryAdmin", "Manager" or "Employee".
    [MaxLength(50)]
    public string RoleName { get; set; } = string.Empty;

    public ICollection<User> Users { get; set; } = new List<User>();
}
