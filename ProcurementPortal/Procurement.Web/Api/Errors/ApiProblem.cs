using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Procurement.Web.Api.Errors;

// Builds every API error body, so all of them have the same ProblemDetails shape:
// { type, title, status, detail, instance, traceId }. Model validation errors use the same shape plus "errors".
public static class ApiProblem
{
    // camelCase, like the rest of the API's JSON.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ProblemDetails Create(HttpContext context, int status, string detail, string? title = null)
    {
        var problem = new ProblemDetails
        {
            Type = TypeFor(status),
            Title = title ?? TitleFor(status),
            Status = status,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = TraceId(context);
        return problem;
    }

    // For controllers and filters.
    public static ObjectResult Result(HttpContext context, int status, string detail, string? title = null) =>
        new(Create(context, status, detail, title))
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };

    // For middleware and authentication events, which write the response themselves.
    public static async Task WriteAsync(HttpContext context, int status, string detail, string? title = null)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(
            JsonSerializer.Serialize(Create(context, status, detail, title), Json));
    }

    // Empty error responses on /api/* (unknown URL, wrong HTTP method, ...) get a body too.
    public static Task WriteStatusCodePageAsync(StatusCodeContext statusContext)
    {
        var context = statusContext.HttpContext;
        var detail = context.Response.StatusCode switch
        {
            404 => "There is no API endpoint at this address.",
            405 => $"This endpoint does not accept {context.Request.Method} requests.",
            415 => "Send the request body as JSON (Content-Type: application/json).",
            _ => "The request could not be completed."
        };
        return WriteAsync(context, context.Response.StatusCode, detail);
    }

    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    private static string TitleFor(int status) => status switch
    {
        400 => "Invalid request",
        401 => "Not signed in",
        403 => "Not allowed",
        404 => "Not found",
        405 => "Method not allowed",
        409 => "Conflict",
        415 => "Unsupported media type",
        500 => "Server error",
        _ => "Error"
    };

    private static string? TypeFor(int status) => status switch
    {
        400 => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
        401 => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
        403 => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
        404 => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
        405 => "https://tools.ietf.org/html/rfc9110#section-15.5.6",
        409 => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
        415 => "https://tools.ietf.org/html/rfc9110#section-15.5.16",
        500 => "https://tools.ietf.org/html/rfc9110#section-15.6.1",
        _ => null
    };
}
