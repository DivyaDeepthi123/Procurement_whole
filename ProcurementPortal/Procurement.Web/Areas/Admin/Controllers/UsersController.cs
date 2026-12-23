using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Admin.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Admin.Controllers;

// SystemAdmin: create, edit, deactivate and reactivate users.
[Area("Admin")]
[Authorize(Roles = AppRoles.SystemAdmin)]
public class UsersController : PortalController
{
    private const string CreatedKey = "Admin.CreatedUser";
    private const string ReassignFromKey = "Admin.ReassignFrom";
    public const string AssignManagerKey = "AssignManager";
    public const string ReassignTeamKey = "ReassignTeam";
    private readonly IUserService _users;

    public UsersController(IUserService users)
    {
        _users = users;
    }

    // ---------------------------------------------------------------- List

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? roleId, string? status, int page = 1)
    {
        bool? isActive = status switch
        {
            "active" => true,
            "inactive" => false,
            _ => null,
        };
        var result = await _users.GetUsersPageAsync(ActorId, new PageQuery(page), search, roleId, isActive);
        var paged = PagedList<UserDto.Response>.From(result);
        await PrepareManagerPromptsAsync(Request.Path + Request.QueryString);
        return View(
            new UserListViewModel
            {
                Search = search,
                RoleId = roleId,
                Status = status,
                Users = paged,
                Pager = PagerModel.For(
                    paged,
                    nameof(Index),
                    new
                    {
                        search,
                        roleId,
                        status,
                    }
                ),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await _users.GetUserByIdAsync(ActorId, id);
        await PrepareManagerPromptsAsync(Url.Action(nameof(Details), new { id }));
        return View(user);
    }

    // ---------------------------------------------------------------- Create

    [HttpGet]
    public async Task<IActionResult> Create(int? roleId)
    {
        var model = new UserFormViewModel { RoleId = roleId };
        await FillListsAsync(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(UserFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            UserDto.Created? created = null;
            if (
                await TryUserActionAsync(async () => created = await _users.CreateUserAsync(ActorId, model.ToDto()))
                && created is not null
            )
            {
                // Shown once on the next page; the password is stored only as a hash and can't be shown again.
                TempData[CreatedKey] = JsonSerializer.Serialize(
                    new CreatedUserViewModel
                    {
                        UserId = created.UserId,
                        FullName = created.FullName,
                        Email = created.Email,
                        RoleName = created.RoleName,
                        ManagerName = created.ManagerName,
                        Username = created.Username,
                        TemporaryPassword = created.TemporaryPassword,
                    }
                );
                return RedirectToAction(nameof(Credentials));
            }
        }

        await FillListsAsync(model);
        return View(model);
    }

    [HttpGet]
    public IActionResult Credentials()
    {
        if (
            TempData[CreatedKey] is not string json
            || JsonSerializer.Deserialize<CreatedUserViewModel>(json) is not { } model
        )
        {
            TempData["Info"] = "A temporary password is shown only once, right after the user is created.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    // ---------------------------------------------------------------- Edit

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _users.GetUserByIdAsync(ActorId, id);
        if (user.RoleName == AppRoles.SystemAdmin)
            return ToMyProfile();

        var model = new UserFormViewModel
        {
            UserId = user.UserId,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            RoleId = user.RoleId,
            ManagerId = user.RoleName == AppRoles.Employee ? user.ManagerId : null,
            Username = user.Username,
        };
        await FillListsAsync(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, UserFormViewModel model)
    {
        var current = await _users.GetUserByIdAsync(ActorId, id);
        if (current.RoleName == AppRoles.SystemAdmin)
            return ToMyProfile();

        model.UserId = id;
        model.Username = current.Username;

        if (ModelState.IsValid && await TryUserActionAsync(() => _users.UpdateUserAsync(ActorId, id, model.ToDto())))
        {
            Success($"{model.FirstName} {model.LastName} was updated.");
            return RedirectToAction(nameof(Details), new { id });
        }

        await FillListsAsync(model);
        return View(model);
    }

    // ---------------------------------------------------------------- Status

    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl)
    {
        var user = await _users.GetUserByIdAsync(ActorId, id);
        if (await TryUserActionWithMessageAsync(() => _users.DeactivateUserAsync(ActorId, id)))
        {
            Success($"{user.FullName} was deactivated.");
            if (user.RoleName == AppRoles.Manager && (await ActiveEmployeesOfAsync(id)) > 0)
                TempData[ReassignFromKey] = id; // the next page asks to move the team
        }
        return BackTo(returnUrl, id);
    }

    [HttpPost]
    public async Task<IActionResult> Reactivate(int id, string? returnUrl)
    {
        var user = await _users.GetUserByIdAsync(ActorId, id);
        if (await TryUserActionWithMessageAsync(() => _users.ReactivateUserAsync(ActorId, id)))
            Success($"{user.FullName} was reactivated.");
        return BackTo(returnUrl, id);
    }

    // ---------------------------------------------------------------- Reassign employees

    // "Move all" in the pop-up shown after a manager is deactivated.
    [HttpPost]
    public async Task<IActionResult> ReassignTeam(int fromManagerId, int? toManagerId, string? returnUrl)
    {
        if (toManagerId is null)
        {
            Error("Choose the manager to move the employees to.");
            TempData[ReassignFromKey] = fromManagerId; // ask again
            return BackTo(returnUrl, fromManagerId);
        }

        var moved = 0;
        if (await TryUserActionWithMessageAsync(async () => moved = await _users.ReassignTeamAsync(ActorId, fromManagerId, toManagerId.Value)))
        {
            var manager = await _users.GetUserByIdAsync(ActorId, toManagerId.Value);
            Success($"{moved} {(moved == 1 ? "employee was" : "employees were")} moved to {manager.FullName}.");
        }
        return BackTo(returnUrl, fromManagerId);
    }

    // The "Assign manager" pop-up for one employee.
    [HttpPost]
    public async Task<IActionResult> AssignManager(int id, int? managerId, string? returnUrl)
    {
        if (managerId is null)
        {
            Error("Choose a manager.");
            return BackTo(returnUrl, id);
        }

        UserDto.Response? updated = null;
        if (await TryUserActionWithMessageAsync(async () => updated = await _users.AssignManagerAsync(ActorId, id, managerId.Value)))
            Success($"{updated!.FullName} now reports to {updated.ManagerName}.");
        return BackTo(returnUrl, id);
    }

    // ---------------------------------------------------------------- Helpers

    // Data for the two pop-ups on the list and details pages.
    private async Task PrepareManagerPromptsAsync(string? returnUrl)
    {
        var managers = (await _users.GetAllUsersAsync(ActorId, roleId: AppRoles.ManagerId, isActive: true))
            .OrderBy(m => m.FullName)
            .Select(m => new SelectListItem($"{m.FullName} ({m.Username})", m.UserId.ToString()))
            .ToList();

        ViewData[AssignManagerKey] = new AssignManagerViewModel { Managers = managers, ReturnUrl = returnUrl };

        if (TempData[ReassignFromKey] is int fromId)
        {
            var from = await _users.GetUserByIdAsync(ActorId, fromId);
            var count = await ActiveEmployeesOfAsync(fromId);
            if (count > 0)
                ViewData[ReassignTeamKey] = new ReassignTeamViewModel
                {
                    FromManagerId = fromId,
                    FromManagerName = from.FullName,
                    ActiveEmployeeCount = count,
                    Managers = managers.Where(m => m.Value != fromId.ToString()).ToList(),
                    ReturnUrl = returnUrl,
                };
        }
    }

    private async Task<int> ActiveEmployeesOfAsync(int managerId)
    {
        var employees = await _users.GetAllUsersAsync(ActorId, roleId: AppRoles.EmployeeId, isActive: true);
        return employees.Count(e => e.ManagerId == managerId);
    }

    // The System Admin edits their own name and email on My profile, not here.
    private IActionResult ToMyProfile()
    {
        return RedirectToAction("Profile", "Account", new { area = "Identity" });
    }

    private IActionResult BackTo(string? returnUrl, int id)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Details), new { id });
    }

    private async Task FillListsAsync(UserFormViewModel model)
    {
        model.Roles = AppRoles.Assignable.Select(r => new SelectListItem(r.Label, r.Id.ToString()));
        var managers = await _users.GetAllUsersAsync(ActorId, roleId: AppRoles.ManagerId, isActive: true);
        model.Managers = managers
            .Where(m => m.UserId != model.UserId)
            .OrderBy(m => m.FullName)
            .Select(m => new SelectListItem($"{m.FullName} ({m.Username})", m.UserId.ToString()));
    }
}
