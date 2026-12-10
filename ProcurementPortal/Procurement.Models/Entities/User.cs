using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Procurement.Models.Entities;

public class User
{
    [Key]
    public int UserId { get; set; }

    [Required, MaxLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string LastName { get; set; } = string.Empty;
    //This is for Readaability purpose. Database doesn't contain this field
    [NotMapped]
    public string FullName => $"{FirstName} {LastName}";

    //Generated from First and Last names
    [Required, MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required, MaxLength(150), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    // True while the user still has the generated temporary password.
    public bool MustChangePassword { get; set; } = true;

    public int RoleId { get; set; }
    [ForeignKey(nameof(RoleId))]
    public Role Role { get; set; } = null!;

    // Required for everyone except the SystemAdmin:
    //   Employee -> a Manager;  Manager / InventoryAdmin -> the SystemAdmin;  SystemAdmin -> null
    public int? ManagerId { get; set; }

    [ForeignKey(nameof(ManagerId))]
    public User? Manager { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Users who report to this user.
    public ICollection<User> DirectReports { get; set; } = new List<User>();

    public ICollection<PurchaseRequest> PurchaseRequests { get; set; } = new List<PurchaseRequest>();
    // Requests this user approved or rejected as a manager.
    public ICollection<PurchaseRequest> ApprovedRequests { get; set; } = new List<PurchaseRequest>();
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
    public ICollection<PurchaseOrder> PurchaseOrdersCreated { get; set; } = new List<PurchaseOrder>();
}
