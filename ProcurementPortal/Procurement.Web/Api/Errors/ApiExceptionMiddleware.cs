using Microsoft.EntityFrameworkCore;
using Procurement.Business.Interfaces;

namespace Procurement.Web.Api.Errors;

// Catches every exception thrown while handling an /api/* request and returns a ProblemDetails body.
//   ArgumentException            -> 400  (invalid input)
//   UnauthorizedAccessException  -> 401  (not logged in) / 403 (logged in, but wrong role or not allowed)
//   KeyNotFoundException         -> 404
//   InvalidOperationException    -> 409  (a business rule was broken)
//   DbUpdate(Concurrency)Exception -> 409 with a generic message
//   anything else                -> 500 with a generic message
// Only exceptions thrown by our own code (Procurement.Business / Procurement.Web) show their message:
// those are written for users. The same exception types thrown by a framework or the database are
// treated as 500. Stack traces and database errors never reach the client; they are logged here.
public class ApiExceptionMiddleware
{
    private static readonly HashSet<string> OwnAssemblies = new()
    {
        typeof(IUserService).Assembly.GetName().Name!,
        typeof(ApiExceptionMiddleware).Assembly.GetName().Name!
    };

    private const string GenericMessage =
        "An unexpected error occurred. Please try again. If it keeps happening, contact the administrator and quote the traceId.";

    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionMiddleware> _logger;

    public ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client went away; there is nobody to answer.
        }
        catch (Exception ex)
        {
            var (status, detail) = Map(ex, context);
            var traceId = ApiProblem.TraceId(context);

            if (status >= 500)
                _logger.LogError(ex, "Unhandled error on {Method} {Path} (traceId {TraceId}).",
                    context.Request.Method, context.Request.Path, traceId);
            else
                _logger.LogWarning(ex, "{Status} on {Method} {Path} (traceId {TraceId}): {Message}",
                    status, context.Request.Method, context.Request.Path, traceId, ex.Message);

            if (context.Response.HasStarted)
                throw;   // part of the response is already sent; it can't be replaced by an error body

            context.Response.Clear();
            await ApiProblem.WriteAsync(context, status, detail);
        }
    }

    private static (int Status, string Detail) Map(Exception ex, HttpContext context)
    {
        // Database errors that escaped a service: never show the database's own text.
        if (ex is DbUpdateConcurrencyException)
            return (409, "This record was changed by someone else at the same time. Please reload and try again.");
        if (ex is DbUpdateException)
            return (409, "The change could not be saved because it conflicts with existing data.");

        if (ex.Source is null || !OwnAssemblies.Contains(ex.Source))
            return (500, GenericMessage);

        var loggedIn = context.User.Identity?.IsAuthenticated == true;
        return ex switch
        {
            ArgumentException => (400, ex.Message),
            UnauthorizedAccessException => (loggedIn ? 403 : 401, ex.Message),
            KeyNotFoundException => (404, ex.Message),
            InvalidOperationException => (409, ex.Message),
            _ => (500, GenericMessage)
        };
    }
}
