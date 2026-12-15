using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Procurement.Business.Interfaces;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Filters;

// Registered for every controller in Program.cs.
// Turns the exceptions the business services throw on purpose into the error page with their message,
// so controllers don't need try/catch around service calls:
//   UnauthorizedAccessException -> 401 (not logged in) / 403 (not allowed)
//   KeyNotFoundException        -> 404
//   ArgumentException, InvalidOperationException -> 400
// Only exceptions thrown by Procurement.Business are handled: their messages are written for users.
// Anything else (bugs, database down) is left to UseExceptionHandler, which shows a generic message
// and never the technical details.
public class ServiceExceptionFilter : IExceptionFilter
{
    private static readonly string BusinessAssembly = typeof(IUserService).Assembly.GetName().Name!;

    private readonly IModelMetadataProvider _metadataProvider;
    private readonly ILogger<ServiceExceptionFilter> _logger;

    public ServiceExceptionFilter(IModelMetadataProvider metadataProvider, ILogger<ServiceExceptionFilter> logger)
    {
        _metadataProvider = metadataProvider;
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        var ex = context.Exception;

        // /api/* answers with JSON: ApiExceptionMiddleware handles its exceptions.
        if (Api.Auth.ApiAuth.IsApiRequest(context.HttpContext) || ex.Source != BusinessAssembly)
            return;

        var loggedIn = context.HttpContext.User.Identity?.IsAuthenticated == true;
        (int Status, string Title)? error = ex switch
        {
            UnauthorizedAccessException => loggedIn ? (403, "Access denied") : (401, "Please sign in"),
            KeyNotFoundException => (404, "Not found"),
            ArgumentException => (400, "Invalid input"),
            InvalidOperationException => (400, "This action could not be completed"),
            _ => null
        };
        if (error is null)
            return;

        _logger.LogWarning("{ExceptionType} on {Path}: {Message}", ex.GetType().Name, context.HttpContext.Request.Path, ex.Message);

        context.Result = new ViewResult
        {
            ViewName = "Error",
            StatusCode = error.Value.Status,
            ViewData = new ViewDataDictionary<ErrorViewModel>(_metadataProvider, context.ModelState)
            {
                Model = new ErrorViewModel
                {
                    StatusCode = error.Value.Status,
                    Title = error.Value.Title,
                    Message = ex.Message,
                    RequestId = context.HttpContext.TraceIdentifier
                }
            }
        };
        context.ExceptionHandled = true;
    }
}
