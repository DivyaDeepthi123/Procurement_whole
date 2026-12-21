using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Procurement.Business.Interfaces;

namespace Procurement.Web.Auth;

// Authentication for the MVC pages: a sign-in cookie is the default scheme.
// The existing schemes are kept under their own names: Azure AD ("Bearer") and the API's own JWT ("ApiJwt",
// registered in Api/ApiSetup.cs). /api/* controllers name their scheme explicitly, so they are unaffected.
public static class PortalAuthSetup
{
    public const string LoginPath = "/Identity/Account/Login";

    public static IServiceCollection AddPortalAuthentication(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IPortalSignInService, CookieSignInService>();

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(
                CookieAuthenticationDefaults.AuthenticationScheme,
                options =>
                {
                    options.LoginPath = LoginPath;
                    options.LogoutPath = "/Identity/Account/Logout";
                    options.Cookie.Name = "Procurement.Auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;

                    options.Events = new CookieAuthenticationEvents
                    {
                        // A signed-in user without the role for a page: answer 403 on the same URL, so the
                        // status code page (Program.cs) shows the friendly "Access denied" page.
                        OnRedirectToAccessDenied = context =>
                        {
                            context.Response.StatusCode = StatusCodes.Status403Forbidden;
                            return Task.CompletedTask;
                        },
                        OnValidatePrincipal = ValidatePrincipalAsync,
                    };
                }
            )
            // Microsoft Entra ID bearer tokens, unchanged from before (named "Bearer", no longer the default).
            .AddMicrosoftIdentityWebApi(configuration.GetSection("AzureAd"), JwtBearerDefaults.AuthenticationScheme);

        return services;
    }

    // On every request: a user who was deactivated, removed, or whose role or password state changed since
    // signing in gets the current state from the database (or is signed out), instead of what the cookie says.
    private static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        if (
            context.Principal is null
            || !int.TryParse(context.Principal.FindFirst(PortalClaims.UserId)?.Value, out var userId)
        )
        {
            context.RejectPrincipal();
            return;
        }

        var users = context.HttpContext.RequestServices.GetRequiredService<IUserService>();
        try
        {
            var current = await users.GetMyProfileAsync(userId);
            var principal = context.Principal;
            if (
                principal.GetRole() != current.RoleName
                || principal.MustChangePassword() != current.MustChangePassword
                || principal.GetFullName() != current.FullName
                || principal.Identity?.Name != current.Username
            )
            {
                context.ReplacePrincipal(CookieSignInService.CreatePrincipal(current));
                context.ShouldRenew = true;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or KeyNotFoundException)
        {
            // Deactivated or no longer exists.
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
