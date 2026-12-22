using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Models.DTOs;
using Procurement.Web.Auth;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Admin.Models;

public class UserListViewModel
{
    public string? Search { get; set; }
    public int? RoleId { get; set; }

    // "active", "inactive" or empty for all.
    public string? Status { get; set; }

    public PagedList<UserDto.Response> Users { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || RoleId.HasValue || !string.IsNullOrEmpty(Status);
}

// The "Assign manager" pop-up opened from a "Needs manager" button (one employee).
public class AssignManagerViewModel
{
    public IEnumerable<SelectListItem> Managers { get; set; } = Enumerable.Empty<SelectListItem>();
    public string? ReturnUrl { get; set; }
}

// Shown once right after a manager with active employees is deactivated: move them all to another manager.
public class ReassignTeamViewModel
{
    public int FromManagerId { get; set; }
    public string FromManagerName { get; set; } = string.Empty;
    public int ActiveEmployeeCount { get; set; }
    public IEnumerable<SelectListItem> Managers { get; set; } = Enumerable.Empty<SelectListItem>();
    public string? ReturnUrl { get; set; }
}

// Create and edit form (SystemAdmin). Username, password and status are never set here.
public class UserFormViewModel : IValidatableObject
{
    public int? UserId { get; set; }

    [Required(ErrorMessage = "First name is required.")]
    [MaxLength(50)]
    [Display(Name = "First name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [MaxLength(50)]
    [Display(Name = "Last name")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [MaxLength(150)]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a role.")]
    [Display(Name = "Role")]
    public int? RoleId { get; set; }

    // Required for an Employee; Managers and Inventory Admins report to the System Admin automatically.
    [Display(Name = "Manager")]
    public int? ManagerId { get; set; }

    public string? Username { get; set; }

    public IEnumerable<SelectListItem> Roles { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Managers { get; set; } = Enumerable.Empty<SelectListItem>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RoleId == AppRoles.EmployeeId && ManagerId is null)
            yield return new ValidationResult("An employee must have a manager.", new[] { nameof(ManagerId) });
    }

    public UserDto.Save ToDto() => new()
    {
        FirstName = FirstName,
        LastName = LastName,
        Email = Email,
        RoleId = RoleId ?? 0,
        ManagerId = RoleId == AppRoles.EmployeeId ? ManagerId : null
    };
}

// Shown once after a user is created (from TempData), so the admin can pass the login on.
public class CreatedUserViewModel
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string? ManagerName { get; set; }
    public string Username { get; set; } = string.Empty;
    public string TemporaryPassword { get; set; } = string.Empty;
}
