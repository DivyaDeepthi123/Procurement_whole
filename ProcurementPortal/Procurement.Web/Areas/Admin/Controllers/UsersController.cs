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
        return View(await _users.GetUserByIdAsync(ActorId, id));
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
        model.IsSystemAdmin = false;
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
        var model = new UserFormViewModel
        {
            UserId = user.UserId,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            RoleId = user.RoleId,
            ManagerId = user.RoleName == AppRoles.Employee ? user.ManagerId : null,
            IsSystemAdmin = user.RoleName == AppRoles.SystemAdmin,
            Username = user.Username,
        };
        await FillListsAsync(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, UserFormViewModel model)
    {
        var current = await _users.GetUserByIdAsync(ActorId, id);
        model.UserId = id;
        model.Username = current.Username;
        model.IsSystemAdmin = current.RoleName == AppRoles.SystemAdmin;
        if (model.IsSystemAdmin)
        {
            model.RoleId = current.RoleId; // the SystemAdmin's role can't change
            ModelState.Remove(nameof(model.RoleId));
        }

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
            Success($"{user.FullName} was deactivated and can no longer sign in.");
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

    // ---------------------------------------------------------------- Helpers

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
