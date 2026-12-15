using System.Security.Claims;

namespace Procurement.Web.Api.Auth;

// Names shared by the API's JWT login.
public static class ApiAuth
{
    // Authentication scheme for /api/* (our own tokens). The existing Azure AD "Bearer" scheme is separate.
    public const string Scheme = "ApiJwt";

    // Claim names inside our tokens (kept short and unmapped).
    public const string UserIdClaim = "sub";
    public const string UsernameClaim = "name";
    public const string RoleClaim = "role";
    public const string MustChangePasswordClaim = "must_change_password";

    public static bool IsApiRequest(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
}

public static class ClaimsPrincipalExtensions
{
    // The logged-in user's id, from their token. Controllers use this as the actorId for every service
    // call, so it is never taken from the request body, route or query string.
    public static int GetActorId(this ClaimsPrincipal user)
    {
        var value = user.FindFirst(ApiAuth.UserIdClaim)?.Value;
        return int.TryParse(value, out var id)
            ? id
            : throw new UnauthorizedAccessException("Please log in to use this endpoint.");
    }

    public static bool MustChangePassword(this ClaimsPrincipal user) =>
        string.Equals(user.FindFirst(ApiAuth.MustChangePasswordClaim)?.Value, "true", StringComparison.OrdinalIgnoreCase);
}
