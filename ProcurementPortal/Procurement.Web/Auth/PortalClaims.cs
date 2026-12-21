using System.Security.Claims;

namespace Procurement.Web.Auth;

// Claims carried by the pages' sign-in cookie. Whatever signs the user in (today the local login,
// later Microsoft Entra ID) must produce a principal with these claims; the pages only read them.
public static class PortalClaims
{
    public const string UserId = "portal:user_id";
    public const string FullName = "portal:full_name";
    public const string MustChangePassword = "portal:must_change_password";

    // Standard types, so User.Identity.Name and User.IsInRole work.
    public const string Username = ClaimTypes.Name;
    public const string Role = ClaimTypes.Role;
}

public static class PortalClaimsPrincipalExtensions
{
    // The logged-in user's id. Controllers pass it to the services as actorId; it is never taken from the request.
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst(PortalClaims.UserId)?.Value, out var id)
            ? id
            : throw new UnauthorizedAccessException("Please sign in.");

    public static string GetFullName(this ClaimsPrincipal user) =>
        user.FindFirst(PortalClaims.FullName)?.Value ?? user.Identity?.Name ?? string.Empty;

    public static string GetRole(this ClaimsPrincipal user) => user.FindFirst(PortalClaims.Role)?.Value ?? string.Empty;

    public static bool MustChangePassword(this ClaimsPrincipal user) =>
        string.Equals(
            user.FindFirst(PortalClaims.MustChangePassword)?.Value,
            "true",
            StringComparison.OrdinalIgnoreCase
        );
}
