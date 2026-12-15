using Microsoft.AspNetCore.Mvc;
using Procurement.Models.DTOs;

namespace Procurement.Web.Api.Errors;

// Success body of every API action: { "message": "...", "data": ... }.
public record ApiResponse(string Message, object? Data = null);

// Turns a service's ServiceResult into the HTTP response:
//   success -> 200 (or 201 for a create) with { message, data }
//   failure -> ProblemDetails with 400 (Validation), 403 (Forbidden), 404 (NotFound) or 409 (Conflict).
public static class ServiceResultExtensions
{
    public static IActionResult ToActionResult(this ControllerBase controller, ServiceResult result) =>
        result.Success
            ? controller.Ok(new ApiResponse(result.Message))
            : Failure(controller, result);

    public static IActionResult ToActionResult<T>(this ControllerBase controller, ServiceResult<T> result) =>
        result.Success
            ? controller.Ok(new ApiResponse(result.Message, result.Data))
            : Failure(controller, result);

    // For create actions: 201 with the new record's id in data.
    public static IActionResult ToCreatedResult<T>(this ControllerBase controller, ServiceResult<T> result) =>
        result.Success
            ? controller.StatusCode(StatusCodes.Status201Created, new ApiResponse(result.Message, result.Data))
            : Failure(controller, result);

    // For service methods that return data instead of a ServiceResult (queries, UserService):
    // 200 with { message, data }. Their failures are exceptions, handled by ApiExceptionMiddleware.
    public static IActionResult Success(this ControllerBase controller, string message, object? data = null) =>
        controller.Ok(new ApiResponse(message, data));

    // Same, 201 for a create.
    public static IActionResult CreatedSuccess(this ControllerBase controller, string message, object? data = null) =>
        controller.StatusCode(StatusCodes.Status201Created, new ApiResponse(message, data));

    private static IActionResult Failure(ControllerBase controller, ServiceResult result)
    {
        var status = result.Error switch
        {
            ServiceErrors.NotFound => StatusCodes.Status404NotFound,
            ServiceErrors.Forbidden => StatusCodes.Status403Forbidden,
            ServiceErrors.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return ApiProblem.Result(controller.HttpContext, status, result.Message);
    }
}
