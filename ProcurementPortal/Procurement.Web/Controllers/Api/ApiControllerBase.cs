using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Web.Api.Auth;

namespace Procurement.Web.Controllers.Api;

// Base class for every JSON API controller (routes under /api/...).
//   - Requires our JWT (scheme ApiJwt) unless an action says [AllowAnonymous].
//   - Blocks everything except change-password while the user must change their password.
//   - [ApiController]: invalid models answer 400 with a ValidationProblemDetails body (with traceId).
// Return service results with this.ToActionResult(result) / this.ToCreatedResult(result); exceptions
// are turned into ProblemDetails by ApiExceptionMiddleware, so actions need no try/catch.
[ApiController]
[Authorize(AuthenticationSchemes = ApiAuth.Scheme)]
[TypeFilter(typeof(MustChangePasswordFilter))]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    // The logged-in user's id, from the token. Pass it to the services; never read it from the request.
    protected int ActorId => User.GetActorId();
}
