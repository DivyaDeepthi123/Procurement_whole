using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Models.DTOs;
using Procurement.Web.Auth;

namespace Procurement.Web.Controllers;

// Base class for every MVC page controller (not the /api/* controllers).
//   - Signed-in users only (the cookie scheme), unless an action says [AllowAnonymous].
//   - Every POST must carry the anti-forgery token (forms get it automatically from the form tag helper).
//   - A user with a temporary password is sent to Change Password first.
// Pass ActorId to the services; it is never read from the request.
[Authorize]
[AutoValidateAntiforgeryToken]
[TypeFilter(typeof(RequirePasswordChangeFilter))]
public abstract class PortalController : Controller
{
    protected int ActorId => User.GetUserId();

    // Message shown once on the next page by _Alerts (PRG pattern).
    protected void Success(string message)
    {
        TempData["Success"] = message;
    }

    protected void Error(string message)
    {
        TempData["Error"] = message;
    }

    protected void ShowResult(ServiceResult result)
    {
        if (result.Success)
            Success(result.Message);
        else
            Error(result.Message);
    }

    // Runs a UserService action, whose business-rule failures are exceptions. A rule or input failure is put
    // in ModelState (shown above the form) and false is returned; anything else goes to the error page.
    protected async Task<bool> TryUserActionAsync(Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return false;
        }
    }

    // Same as above for a redirecting action: the failure goes to TempData instead of ModelState.
    protected async Task<bool> TryUserActionWithMessageAsync(Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            Error(ex.Message);
            return false;
        }
    }

    // Only redirect to a local URL (e.g. the page a user wanted before signing in).
    protected IActionResult RedirectToLocal(string? returnUrl)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home", new { area = "" });
    }

    // Same, with the page to use when returnUrl is missing or not local.
    protected IActionResult RedirectToLocal(string? returnUrl, string fallbackUrl)
    {
        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : fallbackUrl);
    }
}
