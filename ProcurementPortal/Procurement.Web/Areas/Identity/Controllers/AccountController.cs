using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Identity.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;

namespace Procurement.Web.Areas.Identity.Controllers;

// Every user: sign in, sign out, profile and password.
[Area("Identity")]
public class AccountController : PortalController
{
    private readonly IPortalSignInService _signIn;
    private readonly IUserService _users;

    public AccountController(IPortalSignInService signIn, IUserService users)
    {
        _signIn = signIn;
        _users = users;
    }

    // ---------------------------------------------------------------- Login / logout

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToLocal(returnUrl);
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        UserDto.Response user;
        try
        {
            user = await _signIn.PasswordSignInAsync(model.Username, model.Password);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Password = string.Empty;
            return View(model);
        }

        if (user.MustChangePassword)
        {
            TempData["Info"] = "You signed in with a temporary password. Please choose a new password to continue.";
            return RedirectToAction(nameof(ChangePassword));
        }

        Success($"Welcome back, {user.FirstName}.");
        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost, AllowWithTemporaryPassword]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        TempData["Info"] = "You have been signed out.";
        return RedirectToAction(nameof(Login));
    }

    // ---------------------------------------------------------------- Profile

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetMyProfileAsync(ActorId);
        return View(
            new ProfileViewModel
            {
                User = user,
                Edit = new ProfileEditViewModel
                {
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email,
                },
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Profile([Bind(Prefix = "Edit")] ProfileEditViewModel edit)
    {
        if (ModelState.IsValid)
        {
            UserDto.Response? updated = null;
            var ok = await TryUserActionAsync(
                async () =>
                    updated = await _users.UpdateMyProfileAsync(
                        ActorId,
                        new UserDto.UpdateDTO
                        {
                            FirstName = edit.FirstName,
                            LastName = edit.LastName,
                            Email = edit.Email,
                        }
                    )
            );
            if (ok && updated is not null)
            {
                await _signIn.RefreshSignInAsync(updated); // the navbar shows the new name
                Success("Your profile was updated.");
                return RedirectToAction(nameof(Profile));
            }
        }

        return View(new ProfileViewModel { User = await _users.GetMyProfileAsync(ActorId), Edit = edit });
    }

    // ---------------------------------------------------------------- Change password

    [HttpGet, AllowWithTemporaryPassword]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel { IsForced = User.MustChangePassword() });
    }

    [HttpPost, AllowWithTemporaryPassword]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        model.IsForced = User.MustChangePassword();
        if (!ModelState.IsValid)
            return View(model);

        UserDto.Response user;
        try
        {
            user = await _users.ChangePasswordAsync(ActorId, model.CurrentPassword, model.NewPassword);
        }
        catch (ArgumentException ex)
        {
            // Wrong current password, or the new one is too weak / unchanged.
            var field = ex.Message.Contains("current password", StringComparison.OrdinalIgnoreCase)
                ? nameof(model.CurrentPassword)
                : nameof(model.NewPassword);
            ModelState.AddModelError(field, ex.Message);
            return View(model);
        }

        await _signIn.RefreshSignInAsync(user); // clears the MustChangePassword claim
        Success("Your password was changed.");
        return RedirectToAction("Index", "Home", new { area = "" });
    }
}
