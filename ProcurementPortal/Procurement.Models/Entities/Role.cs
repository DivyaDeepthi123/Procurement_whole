using System.ComponentModel.DataAnnotations;
using Procurement.Models.Enums;

namespace Procurement.Models.Entities;

public class Role
{
    [Key]
    public int RoleId { get; set; }

    public RoleName RoleName { get; set; }

    public ICollection<User> Users { get; set; } = new List<User>();
}
