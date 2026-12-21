using Procurement.Models.DTOs;

namespace Procurement.Web.Auth;

// The only place the pages sign users in and out. The local username/password login lives behind this
// interface (CookieSignInService); to move to Microsoft Entra ID, register an implementation that issues
// the same PortalClaims after the OpenID Connect sign-in and change only the Login actions.
public interface IPortalSignInService
{
    // Checks the username (or email) and password and signs the user in.
    // Wrong login or a deactivated account throws UnauthorizedAccessException with a message to show.
    Task<UserDto.Response> PasswordSignInAsync(string usernameOrEmail, string password);

    // Signs the given user in again, e.g. after a password change cleared MustChangePassword.
    Task RefreshSignInAsync(UserDto.Response user);

    Task SignOutAsync();
}
