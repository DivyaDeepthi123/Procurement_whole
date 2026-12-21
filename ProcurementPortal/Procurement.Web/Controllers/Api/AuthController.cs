using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// Login. Profile and change-password are in AccountController.
[Route("api/auth")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public class AuthController : ApiControllerBase
{
    private readonly IUserService _users;
    private readonly JwtTokenService _tokens;

    public AuthController(IUserService users, JwtTokenService tokens)
    {
        _users = users;
        _tokens = tokens;
    }

    public class LoginRequest
    {
        // Username or email.
        [Required, MaxLength(150)]
        public string Username { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public record LoginResponse(
        string Token,
        DateTime ExpiresAtUtc,
        bool MustChangePassword,
        int UserId,
        string Username,
        string Role
    );

    /// <summary>Logs in with username (or email) and password and returns a JWT. Wrong login or a deactivated account: 401.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _users.LoginAsync(request.Username, request.Password);
        return this.Success(
            user.MustChangePassword
                ? "Logged in. You must change your temporary password (POST /api/account/change-password) before using the other endpoints."
                : "Logged in.",
            CreateLoginResponse(_tokens, user)
        );
    }

    // Shared with AccountController.ChangePassword, which returns a fresh token.
    internal static LoginResponse CreateLoginResponse(JwtTokenService tokens, UserDto.Response user)
    {
        var (token, expires) = tokens.CreateToken(user);
        return new LoginResponse(token, expires, user.MustChangePassword, user.UserId, user.Username, user.RoleName);
    }
}
