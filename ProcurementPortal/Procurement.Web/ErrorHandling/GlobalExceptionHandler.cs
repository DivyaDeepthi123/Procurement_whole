using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Procurement.Business.Interfaces;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;
using Procurement.Web.ViewModels;

namespace Procurement.Web.ErrorHandling;

// The one place where every unhandled exception in the application is handled: the JSON API (/api/*)
// and the MVC pages. Controllers and services need no try/catch; they throw, and this decides the answer.
//
//   Exception                       Status                              Message shown
//   ArgumentException               400                                 the exception's message
//   UnauthorizedAccessException     401 (not logged in) / 403 (logged in) the exception's message
//   KeyNotFoundException            404                                 the exception's message
//   InvalidOperationException       409 on the API, 400 on pages        the exception's message
//   DbUpdateConcurrencyException    409                                 fixed "changed by someone else" text
//   DbUpdateException               409                                 fixed "conflicts with existing data" text
//   anything else                   500                                 a generic message
//
// The exception's own message is shown only when our own code threw it (Procurement.Business or
// Procurement.Web): those messages are written for users. The same types thrown by the framework or the
// database are treated as 500. Stack traces and database errors never reach the user; they are logged here
// with the traceId the user sees.
//
// How the answer is sent:
//   /api/*  -> ProblemDetails JSON, written here (ApiProblem).
//   pages   -> the error page: the ErrorViewModel is prepared here, then UseExceptionHandler re-executes
//              /Home/Error, which shows it (HomeController.Error).
//
// Not exceptions, so not here: empty error responses such as an unknown URL (UseStatusCodePages in
// Program.cs / ApiSetup.cs) and failed token checks on the API (JwtBearerEvents in ApiSetup.cs).
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    // HttpContext.Items key under which the prepared ErrorViewModel is handed to HomeController.Error.
    public const string PageErrorKey = "GlobalExceptionHandler.PageError";

    private static readonly HashSet<string> OwnAssemblies = new()
    {
        typeof(IUserService).Assembly.GetName().Name!, // Procurement.Business
        typeof(GlobalExceptionHandler).Assembly.GetName().Name!, // Procurement.Web
    };

    private const string GenericApiMessage =
        "An unexpected error occurred. Please try again. If it keeps happening, contact the administrator and quote the traceId.";

    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        // The client went away; there is nobody to answer.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
            return true;

        // UseExceptionHandler("/Home/Error") has already changed Request.Path to /Home/Error before this runs,
        // so the address the client called comes from IExceptionHandlerPathFeature.
        var originalPath = context.Features.Get<IExceptionHandlerPathFeature>()?.Path;
        if (!string.IsNullOrEmpty(originalPath)
            && new PathString(originalPath).StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            // An API call answers with JSON here; nothing is re-executed, so put the real address back
            // (it is the ProblemDetails "instance" and the path in the log).
            context.Request.Path = originalPath;
        }

        var isApi = ApiAuth.IsApiRequest(context);
        var error = Classify(exception, context, isApi);
        var traceId = ApiProblem.TraceId(context);

        if (error.Status >= 500)
            _logger.LogError(
                exception,
                "Unhandled error on {Method} {Path} (traceId {TraceId}).",
                context.Request.Method,
                context.Request.Path,
                traceId
            );
        else
            _logger.LogWarning(
                exception,
                "{Status} on {Method} {Path} (traceId {TraceId}): {Message}",
                error.Status,
                context.Request.Method,
                context.Request.Path,
                traceId,
                exception.Message
            );

        if (isApi)
        {
            await ApiProblem.WriteAsync(context, error.Status, error.Message ?? GenericApiMessage);
            return true;
        }

        // Pages: null title or message keeps ErrorViewModel's generic text.
        var model = new ErrorViewModel { StatusCode = error.Status, RequestId = traceId };
        if (error.Title is not null)
            model.Title = error.Title;
        if (error.Message is not null)
            model.Message = error.Message;
        context.Items[PageErrorKey] = model;

        return false; // UseExceptionHandler now re-executes /Home/Error, which shows this model
    }

    // Status, page title and user message for an exception. Null title/message means "unexpected error":
    // the user gets a generic text instead of the exception's own.
    private static (int Status, string? Title, string? Message) Classify(Exception ex, HttpContext context, bool isApi)
    {
        // Database errors that escaped a service: never show the database's own text.
        if (ex is DbUpdateConcurrencyException)
            return (
                409,
                "Changed by someone else",
                "This record was changed by someone else at the same time. Please reload and try again."
            );
        if (ex is DbUpdateException)
            return (
                409,
                "Could not be saved",
                "The change could not be saved because it conflicts with existing data."
            );

        if (ex.Source is null || !OwnAssemblies.Contains(ex.Source))
            return (500, null, null);

        var loggedIn = context.User.Identity?.IsAuthenticated == true;
        return ex switch
        {
            ArgumentException => (400, "Invalid input", ex.Message),
            UnauthorizedAccessException => loggedIn
                ? (403, "Access denied", ex.Message)
                : (401, "Please sign in", ex.Message),
            KeyNotFoundException => (404, "Not found", ex.Message),
            InvalidOperationException => (isApi ? 409 : 400, "This action could not be completed", ex.Message),
            _ => (500, null, null),
        };
    }
}

public static class GlobalExceptionHandlerSetup
{
    public static IServiceCollection AddGlobalExceptionHandler(this IServiceCollection services)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // GlobalExceptionHandler logs every exception itself, at the right level and with the traceId;
        // without this the framework would also log each one, even a simple 404, as an error.
        services.AddLogging(logging =>
            logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None)
        );

        return services;
    }

    // Must be the first middleware, so it wraps the whole request.
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app) =>
        app.UseExceptionHandler("/Home/Error");
}
