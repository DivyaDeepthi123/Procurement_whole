using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// Any logged-in user: their own profile and password.
[Route("api/account")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class AccountController : ApiControllerBase
{
    private readonly IUserService _users;
    private readonly JwtTokenService _tokens;

    public AccountController(IUserService users, JwtTokenService tokens)
    {
        _users = users;
        _tokens = tokens;
    }

    public class ChangePasswordRequest
    {
        [Required]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        public string NewPassword { get; set; } = string.Empty;
    }

    /// <summary>Returns the logged-in user's profile.</summary>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile()
    {
        return this.Success("Your profile.", await _users.GetMyProfileAsync(ActorId));
    }

    /// <summary>Updates the logged-in user's first name, last name and email.</summary>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProfile(UserDto.UpdateDTO dto)
    {
        return this.Success("Your profile was updated.", await _users.UpdateMyProfileAsync(ActorId, dto));
    }

    /// <summary>Changes the password (also allowed while a temporary password must be changed) and returns a new token.</summary>
    [HttpPost("change-password")]
    [AllowWhileMustChangePassword]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await _users.ChangePasswordAsync(ActorId, request.CurrentPassword, request.NewPassword);
        return this.Success(
            "Your password was changed. Use the new token from now on.",
            AuthController.CreateLoginResponse(_tokens, user)
        );
    }
}
