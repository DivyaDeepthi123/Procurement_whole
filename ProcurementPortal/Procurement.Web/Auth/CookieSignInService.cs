using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;

namespace Procurement.Web.Auth;

// Local login: IUserService checks the password against the Users table; the result is kept in a cookie.
public sealed class CookieSignInService : IPortalSignInService
{
    private readonly IUserService _users;
    private readonly IHttpContextAccessor _http;

    public CookieSignInService(IUserService users, IHttpContextAccessor http)
    {
        _users = users;
        _http = http;
    }

    public async Task<UserDto.Response> PasswordSignInAsync(string usernameOrEmail, string password)
    {
        var user = await _users.LoginAsync(usernameOrEmail, password);
        await SignInAsync(user);
        return user;
    }

    public Task RefreshSignInAsync(UserDto.Response user) => SignInAsync(user);

    public Task SignOutAsync() =>
        Context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    // Builds the principal every page relies on (see PortalClaims).
    public static ClaimsPrincipal CreatePrincipal(UserDto.Response user)
    {
        var claims = new List<Claim>
        {
            new(PortalClaims.UserId, user.UserId.ToString()),
            new(PortalClaims.Username, user.Username),
            new(PortalClaims.FullName, user.FullName),
            new(PortalClaims.Role, user.RoleName),
            new(PortalClaims.MustChangePassword, user.MustChangePassword ? "true" : "false")
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme,
            PortalClaims.Username, PortalClaims.Role);
        return new ClaimsPrincipal(identity);
    }

    private Task SignInAsync(UserDto.Response user) =>
        Context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, CreatePrincipal(user),
            new AuthenticationProperties { IsPersistent = false });

    private HttpContext Context =>
        _http.HttpContext ?? throw new InvalidOperationException("Sign-in needs an HTTP request.");
}
