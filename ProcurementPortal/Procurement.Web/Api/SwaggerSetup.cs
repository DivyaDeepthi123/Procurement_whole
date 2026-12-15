using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi.Models;
using Procurement.Web.Api.Auth;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Procurement.Web.Api;

// Swagger (OpenAPI) for the JSON API under /api/* only. MVC pages are not listed.
// UI: /swagger  ·  document: /swagger/v1/swagger.json
//
// The document is built per request for the user in the token the page sends:
//   - not logged in            -> only POST /api/auth/login
//   - must change password     -> login and change-password
//   - logged in                -> only the endpoints their role may call
// This only hides endpoints in Swagger. The [Authorize] rules still protect every endpoint.
public static class SwaggerSetup
{
    private const string DocName = "v1";
    private const string BearerScheme = "Bearer";
    private const string DocumentPath = "/swagger/" + DocName + "/swagger.json";

    public static IServiceCollection AddApiSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddHttpContextAccessor();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(DocName, new OpenApiInfo
            {
                Title = "Procurement Portal API",
                Version = DocName,
                Description =
                    "You only see the endpoints your role may call.\n\n" +
                    "1. Call **POST /api/auth/login**. The token is saved for you and your endpoints appear (the login response stays on screen).\n" +
                    "2. If mustChangePassword is true, call **POST /api/account/change-password**; the list updates again.\n" +
                    "3. To switch user, click **Authorize → Logout** and log in again.\n\n" +
                    "You can also paste a token yourself with **Authorize**."
            });

            // Nested DTOs share names (ProductDto.Create, SupplierDto.Create, ...): keep the outer class in the id.
            options.CustomSchemaIds(SchemaId);

            // The /// <summary> comments on the controllers become the endpoint descriptions.
            var xmlFile = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xmlFile))
                options.IncludeXmlComments(xmlFile);

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the token from POST /api/auth/login."
            });
            options.OperationFilter<AuthorizeOperationFilter>();
            options.OperationFilter<SuccessResponsesOnlyFilter>();
        });

        // Which endpoints go in the document depends on who is asking, so the filter needs the request.
        services.AddOptions<SwaggerGenOptions>()
            .Configure<IHttpContextAccessor>((options, accessor) =>
                options.DocInclusionPredicate((_, api) => IsVisible(api, accessor.HttpContext?.User)));

        return services;
    }

    public static IApplicationBuilder UseApiSwagger(this IApplicationBuilder app)
    {
        // Read the token (if any) for the document request only. UseAuthentication runs later in the
        // pipeline and ApiJwt is not the default scheme, so it is done here. A bad or expired token
        // just means "not logged in".
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.Equals(DocumentPath, StringComparison.OrdinalIgnoreCase))
            {
                var result = await context.AuthenticateAsync(ApiAuth.Scheme);
                if (result.Succeeded)
                    context.User = result.Principal;

                // The answer differs per user: never cache it.
                context.Response.Headers.CacheControl = "no-store";
            }
            await next();
        });

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint($"/swagger/{DocName}/swagger.json", "Procurement Portal API v1");
            options.DocumentTitle = "Procurement Portal API";
            options.EnablePersistAuthorization();   // keep the token after a page refresh
            options.DisplayRequestDuration();
            options.DefaultModelsExpandDepth(-1);   // hide the "Schemas" list at the bottom; examples stay on each endpoint

            // swagger-role-filter.js: sends the saved token when the page loads the document, saves the
            // token from login / change-password, and reloads the page when the token changes.
            options.InjectJavascript("/js/swagger-role-filter.js");
            // Must be "function (x) { ... }": Swashbuckle rebuilds the function from the text between the braces,
            // so an arrow function without braces would become an empty function and break the response view.
            options.UseRequestInterceptor("function (request) { return window.swaggerRoleFilter ? window.swaggerRoleFilter.onRequest(request) : request; }");
            options.UseResponseInterceptor("function (response) { return window.swaggerRoleFilter ? window.swaggerRoleFilter.onResponse(response) : response; }");
        });
        return app;
    }

    // Mirrors the API's own rules: only /api/* routes; [AllowAnonymous] for everyone; otherwise a
    // valid token, and while the password must be changed only [AllowWhileMustChangePassword];
    // and every [Authorize(Roles = ...)] on the controller and the action must be met (as ASP.NET does).
    private static bool IsVisible(ApiDescription api, ClaimsPrincipal? user)
    {
        if (api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) != true)
            return false;

        var metadata = api.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
            return true;

        if (user?.Identity?.IsAuthenticated != true)
            return false;

        if (user.MustChangePassword() && !metadata.OfType<AllowWhileMustChangePasswordAttribute>().Any())
            return false;

        return metadata.OfType<IAuthorizeData>()
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles))
            .All(a => a.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Any(user.IsInRole));
    }

    private static string SchemaId(Type type)
    {
        var name = type.IsNested ? $"{type.DeclaringType!.Name}.{type.Name}" : type.Name;
        if (!type.IsGenericType)
            return name;

        var baseName = name[..name.IndexOf('`')];
        return $"{baseName}Of{string.Join("And", type.GetGenericArguments().Select(SchemaId))}";
    }

    // Lists only the success response (200 / 201) of each endpoint. The error codes (400, 401, 403,
    // 404, 409) stay on the controllers' [ProducesResponseType] but are not listed in Swagger; a real
    // error still shows in the live response when you call the endpoint.
    private sealed class SuccessResponsesOnlyFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            foreach (var code in operation.Responses.Keys.Where(code => !code.StartsWith('2')).ToList())
                operation.Responses.Remove(code);
        }
    }

    // Puts the lock (Bearer token) on endpoints that need login, and lists the roles that may call them.
    private sealed class AuthorizeOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var method = context.MethodInfo;
            var attributes = method.GetCustomAttributes(true)
                .Concat(method.DeclaringType?.GetCustomAttributes(true) ?? Array.Empty<object>())
                .ToList();

            if (attributes.OfType<IAllowAnonymous>().Any() || !attributes.OfType<IAuthorizeData>().Any())
                return;

            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = BearerScheme }
                }] = Array.Empty<string>()
            });

            // Roles set on the action, otherwise on the controller.
            var roles = method.GetCustomAttributes<AuthorizeAttribute>(true).FirstOrDefault(a => a.Roles != null)?.Roles
                        ?? method.DeclaringType?.GetCustomAttributes<AuthorizeAttribute>(true).FirstOrDefault(a => a.Roles != null)?.Roles;

            var who = roles == null ? "any logged-in user" : string.Join(" or ", roles.Split(',', StringSplitOptions.TrimEntries));
            operation.Description = string.IsNullOrEmpty(operation.Description)
                ? $"**Role:** {who}"
                : $"{operation.Description}\n\n**Role:** {who}";
        }
    }
}
