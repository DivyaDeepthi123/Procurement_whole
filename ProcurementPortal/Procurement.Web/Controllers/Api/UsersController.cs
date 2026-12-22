using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// SystemAdmin: manage all users. Manager: their own team.
[Route("api/users")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class UsersController : ApiControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users)
    {
        _users = users;
    }

    // ---------------------------------------------------------------- SystemAdmin

    /// <summary>SystemAdmin: creates a user. The response contains the generated username and temporary password (shown once).</summary>
    [HttpPost]
    [Authorize(Roles = ApiRoles.SystemAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(UserDto.Save dto)
    {
        var created = await _users.CreateUserAsync(ActorId, dto);
        return this.CreatedSuccess(
            $"User {created.FullName} was created. Give them the username and temporary password.",
            created
        );
    }

    /// <summary>SystemAdmin: lists users. Optional filters: search (name, username, email), roleId, isActive.</summary>
    [HttpGet]
    [Authorize(Roles = ApiRoles.SystemAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? roleId,
        [FromQuery] bool? isActive
    )
    {
        var users = await _users.GetAllUsersAsync(ActorId, search, roleId, isActive);
        return this.Success($"{users.Count} user(s).", users);
    }

    /// <summary>SystemAdmin: returns one user.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = ApiRoles.SystemAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id)
    {
        return this.Success("User details.", await _users.GetUserByIdAsync(ActorId, id));
    }

    /// <summary>SystemAdmin: updates a user's name, email, role and manager.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = ApiRoles.SystemAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, UserDto.Save dto)
    {
        var user = await _users.UpdateUserAsync(ActorId, id, dto);
        return this.Success($"User {user.FullName} was updated.", user);
    }

    // ---------------------------------------------------------------- SystemAdmin or Manager

    /// <summary>SystemAdmin (any user except a SystemAdmin) or Manager (own employees): deactivates a user.</summary>
    [HttpPatch("{id:int}/deactivate")]
    [Authorize(Roles = ApiRoles.SystemAdminOrManager)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(int id)
    {
        await _users.DeactivateUserAsync(ActorId, id);
        return this.Success($"User {id} is deactivated.");
    }

    /// <summary>SystemAdmin (any user except a SystemAdmin) or Manager (own employees): reactivates a user.</summary>
    [HttpPatch("{id:int}/reactivate")]
    [Authorize(Roles = ApiRoles.SystemAdminOrManager)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reactivate(int id)
    {
        await _users.ReactivateUserAsync(ActorId, id);
        return this.Success($"User {id} is active.");
    }

    // ---------------------------------------------------------------- Manager

    /// <summary>Manager: lists the employees who report to them (active and inactive).</summary>
    [HttpGet("my-team")]
    [Authorize(Roles = ApiRoles.Manager)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTeam()
    {
        var team = await _users.GetMyTeamAsync(ActorId);
        return this.Success($"{team.Count} team member(s).", team);
    }

    /// <summary>Manager: updates the name and email of one of their employees.</summary>
    [HttpPut("my-team/{id:int}")]
    [Authorize(Roles = ApiRoles.Manager)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateTeamMember(int id, UserDto.UpdateDTO dto)
    {
        var user = await _users.UpdateTeamMemberAsync(ActorId, id, dto);
        return this.Success($"{user.FullName} was updated.", user);
    }
}
