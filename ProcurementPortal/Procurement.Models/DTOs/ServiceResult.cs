namespace Procurement.Models.DTOs;

// Kinds of failure a ServiceResult can carry. The web layer turns them into HTTP status codes:
// Validation 400, Forbidden 403, NotFound 404, Conflict 409.
public static class ServiceErrors
{
    // The input is wrong (missing or invalid field, unknown id inside the posted data, ...).
    public const string Validation = "Validation";

    // The user may not do this to this record.
    public const string Forbidden = "Forbidden";

    // The record the action is about doesn't exist (or isn't visible to the user).
    public const string NotFound = "NotFound";

    // The input is fine, but the current state doesn't allow it: wrong status, duplicate name,
    // not enough stock, changed by someone else a moment ago, the database refused the change, ...
    public const string Conflict = "Conflict";
}

// Outcome of a service action (create, update, deactivate, ...).
// Message is short and safe to show to the user, on success and on failure.
public class ServiceResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;

    // One of ServiceErrors on failure; null on success.
    public string? Error { get; init; }

    public static ServiceResult Ok(string message) => new() { Success = true, Message = message };

    // Validation failure (400).
    public static ServiceResult Fail(string message) => Failure(ServiceErrors.Validation, message);
    public static ServiceResult NotFound(string message) => Failure(ServiceErrors.NotFound, message);
    public static ServiceResult Conflict(string message) => Failure(ServiceErrors.Conflict, message);
    public static ServiceResult Forbidden(string message) => Failure(ServiceErrors.Forbidden, message);

    private static ServiceResult Failure(string error, string message) =>
        new() { Success = false, Error = error, Message = message };
}

// Same, plus a value on success (for example the id of the record just created).
public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data, string message) => new() { Success = true, Message = message, Data = data };

    public static new ServiceResult<T> Fail(string message) => Failure(ServiceErrors.Validation, message);
    public static new ServiceResult<T> NotFound(string message) => Failure(ServiceErrors.NotFound, message);
    public static new ServiceResult<T> Conflict(string message) => Failure(ServiceErrors.Conflict, message);
    public static new ServiceResult<T> Forbidden(string message) => Failure(ServiceErrors.Forbidden, message);

    // The same failure, for a method that returns ServiceResult<T>.
    public static ServiceResult<T> From(ServiceResult failure) => Failure(failure.Error ?? ServiceErrors.Validation, failure.Message);

    private static ServiceResult<T> Failure(string error, string message) =>
        new() { Success = false, Error = error, Message = message };
}
