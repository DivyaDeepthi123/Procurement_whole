using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Manager.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Manager.Controllers;

// Manager: their own employees. Can edit contact details and deactivate / reactivate them.
[Area("Manager")]
[Authorize(Roles = AppRoles.Manager)]
public class TeamController : PortalController
{
    private readonly IUserService _users;

    public TeamController(IUserService users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, int page = 1)
    {
        IEnumerable<UserDto.Response> team = await _users.GetMyTeamAsync(ActorId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            team = team.Where(u =>
                u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.Username.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)
            );
        }
        team = status switch
        {
            "active" => team.Where(u => u.IsActive),
            "inactive" => team.Where(u => !u.IsActive),
            _ => team,
        };

        var paged = new PagedList<UserDto.Response>(
            team.OrderByDescending(u => u.IsActive).ThenBy(u => u.FullName),
            page
        );
        return View(
            new TeamListViewModel
            {
                Search = search,
                Status = status,
                Members = paged,
                Pager = PagerModel.For(paged, nameof(Index), new { search, status }),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var member = await FindMemberAsync(id);
        return View(
            new TeamMemberEditViewModel
            {
                UserId = member.UserId,
                Username = member.Username,
                FirstName = member.FirstName,
                LastName = member.LastName,
                Email = member.Email,
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, TeamMemberEditViewModel model)
    {
        var member = await FindMemberAsync(id);
        model.UserId = id;
        model.Username = member.Username;

        if (
            ModelState.IsValid
            && await TryUserActionAsync(
                () =>
                    _users.UpdateTeamMemberAsync(
                        ActorId,
                        id,
                        new UserDto.UpdateDTO
                        {
                            FirstName = model.FirstName,
                            LastName = model.LastName,
                            Email = model.Email,
                        }
                    )
            )
        )
        {
            Success($"{model.FirstName} {model.LastName} was updated.");
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl)
    {
        var member = await FindMemberAsync(id);
        if (await TryUserActionWithMessageAsync(() => _users.DeactivateUserAsync(ActorId, id)))
            Success($"{member.FullName} was deactivated and can no longer sign in.");
        return Back(returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> Reactivate(int id, string? returnUrl)
    {
        var member = await FindMemberAsync(id);
        if (await TryUserActionWithMessageAsync(() => _users.ReactivateUserAsync(ActorId, id)))
            Success($"{member.FullName} was reactivated.");
        return Back(returnUrl);
    }

    // Only the manager's own employees are visible; anyone else is "not found".
    private async Task<UserDto.Response> FindMemberAsync(int id)
    {
        return (await _users.GetMyTeamAsync(ActorId)).FirstOrDefault(u => u.UserId == id)
            ?? throw new KeyNotFoundException("This employee is not in your team.");
    }

    private IActionResult Back(string? returnUrl)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }
}
