using System.ComponentModel.DataAnnotations;
using Procurement.Models.DTOs;

namespace Procurement.Web.Areas.Identity.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username or email.")]
    [MaxLength(150)]
    [Display(Name = "Username or email")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    // Same rule as UserService: 8+ characters with upper, lower, digit and symbol. The service checks it again.
    [Required(ErrorMessage = "Enter a new password.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "The new password must be at least 8 characters long.")]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$",
        ErrorMessage = "The new password must contain an upper-case letter, a lower-case letter, a digit and a symbol."
    )]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm the new password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    // True when the user signed in with a temporary password and must change it before anything else.
    public bool IsForced { get; set; }
}

public class ProfileEditViewModel
{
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
}

public class ProfileViewModel
{
    public UserDto.Response User { get; set; } = new();
    public ProfileEditViewModel Edit { get; set; } = new();
}
