using System.ComponentModel.DataAnnotations;
using Procurement.Models.DTOs;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Manager.Models;

public class ApprovalListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public PagedList<PurchaseRequestDto.ListItem> Requests { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Status);
}

public class ApproveInput
{
    [MaxLength(500, ErrorMessage = "Comments can't be longer than 500 characters.")]
    [Display(Name = "Comments (optional)")]
    public string? ApproveComments { get; set; }
}

public class RejectInput
{
    [Required(ErrorMessage = "Please give a reason for rejecting this request.")]
    [MaxLength(500, ErrorMessage = "The reason can't be longer than 500 characters.")]
    [Display(Name = "Reason for rejection")]
    public string? RejectComments { get; set; }
}

public class ApprovalDetailsViewModel
{
    public PurchaseRequestDto.Details Request { get; set; } = null!;

    [MaxLength(500, ErrorMessage = "Comments can't be longer than 500 characters.")]
    [Display(Name = "Comments (optional)")]
    public string? ApproveComments { get; set; }

    [Required(ErrorMessage = "Please give a reason for rejecting this request.")]
    [MaxLength(500, ErrorMessage = "The reason can't be longer than 500 characters.")]
    [Display(Name = "Reason for rejection")]
    public string? RejectComments { get; set; }
}

public class TeamListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public PagedList<UserDto.Response> Members { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Status);
}

public class TeamMemberEditViewModel
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;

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
