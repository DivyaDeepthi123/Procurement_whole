using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Api;

// Everything the JSON API under /api/* needs, kept out of Program.cs.
public static class ApiSetup
{
    // JWT settings, the ApiJwt bearer scheme and the token service.
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        jwt.Validate();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddSingleton<JwtTokenService>();
        services.AddProblemDetails();

        // A second, named scheme: the existing default "Bearer" scheme (Azure AD) is left as it is.
        services.AddAuthentication()
            .AddJwtBearer(ApiAuth.Scheme, options =>
            {
                options.MapInboundClaims = false;   // keep "sub" and "role" as they are in the token
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = JwtTokenService.SigningKey(jwt),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = ApiAuth.UsernameClaim,
                    RoleClaimType = ApiAuth.RoleClaim
                };

                // 401 / 403 from the token check get the same ProblemDetails body as everything else.
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        var detail = context.AuthenticateFailure is SecurityTokenExpiredException
                            ? "Your session has expired. Please log in again."
                            : "Please log in: send the token from POST /api/auth/login as 'Authorization: Bearer <token>'.";
                        await ApiProblem.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, detail);
                    },
                    OnForbidden = context => ApiProblem.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                        "Your role is not allowed to use this endpoint.")
                };
            });

        return services;
    }

    // /api/* only: exceptions and empty error responses become ProblemDetails JSON.
    // Must run before routing so it wraps the whole request.
    public static IApplicationBuilder UseApiErrorHandling(this IApplicationBuilder app) =>
        app.UseWhen(ApiAuth.IsApiRequest, api =>
        {
            api.UseMiddleware<ApiExceptionMiddleware>();
            api.UseStatusCodePages(ApiProblem.WriteStatusCodePageAsync);
        });
}
