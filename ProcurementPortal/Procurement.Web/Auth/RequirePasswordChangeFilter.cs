using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Procurement.Web.Auth;

// Put on a page action a user with a temporary password may still open (change password, logout).
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWithTemporaryPasswordAttribute : Attribute { }

// On every page: while the user still has a temporary password (MustChangePassword), every page except
// those marked above sends them to Change Password.
public sealed class RequirePasswordChangeFilter : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || !user.MustChangePassword())
            return;

        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<AllowWithTemporaryPasswordAttribute>().Any())
            return;

        context.Result = new RedirectToActionResult("ChangePassword", "Account", new { area = "Identity" });
    }
}
