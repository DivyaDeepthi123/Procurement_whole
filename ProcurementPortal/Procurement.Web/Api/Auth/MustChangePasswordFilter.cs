using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Api.Auth;

// Put on an API action that a user with a temporary password may still call (change password).
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWhileMustChangePasswordAttribute : Attribute { }

// On every API action: while the token says MustChangePassword, only login and change-password work;
// everything else answers 403 with a message saying what to do.
public sealed class MustChangePasswordFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<AllowWhileMustChangePasswordAttribute>().Any())
            return;

        if (context.HttpContext.User.MustChangePassword())
            context.Result = ApiProblem.Result(context.HttpContext, StatusCodes.Status403Forbidden,
                "You must change your temporary password before using the API. Call POST /api/account/change-password, then use the new token it returns.",
                "Password change required");
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
