using System.ComponentModel.DataAnnotations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Business.Services;

// Checks, text clean-up and safe saving shared by the business services.
internal static class ServiceHelpers
{
    // The logged-in user (tracked, with Role). Unknown or deactivated users can do nothing.
    // When role is given (e.g. "InventoryAdmin"), the user must have exactly that role.
    public static async Task<User> RequireActorAsync(IUnitOfWork uow, int actorId, string? role = null)
    {
        var actor = await uow.Users.GetWithDetailsAsync(actorId);
        if (actor is null || !actor.IsActive)
            throw new UnauthorizedAccessException("Your account is not active.");

        if (role is not null && actor.Role.RoleName != role)
            throw new UnauthorizedAccessException($"Only a {role} can perform this action.");

        return actor;
    }

    // Deactivating a product, a supplier or one supplier's offer cancels every Pending purchase request with a
    // line for it, with the reason saved on the request. Stock was never issued for a Pending request, so
    // nothing goes back to stock. Call inside the caller's transaction, before saving the deactivation.
    // productId only: that product; supplierId only: that supplier; both: that supplier's offer of the product.
    // Returns how many requests were cancelled.
    public static async Task<int> CancelPendingRequestsContainingAsync(
        IUnitOfWork uow,
        int? productId,
        int? supplierId,
        DateTime now
    )
    {
        var requests = await uow.PurchaseRequests.GetPendingContainingAsync(productId, supplierId);
        var cancelled = 0;
        foreach (var request in requests)
        {
            var line = request.Items.First(i =>
                (productId == null || i.ProductId == productId) && (supplierId == null || i.SupplierId == supplierId)
            );
            var what = (productId, supplierId) switch
            {
                (null, _) => $"Supplier {line.Supplier.SupplierName}",
                (_, null) => $"'{line.Product.ProductName}'",
                _ => $"'{line.Product.ProductName}' from {line.Supplier.SupplierName}",
            };
            var reason =
                $"Cancelled automatically: {what} was deactivated, so this request can no longer be approved. Please raise a new request.";
            if (await uow.PurchaseRequests.TryCancelPendingAsync(request.RequestId, reason, now))
                cancelled++;
        }
        return cancelled;
    }

    // " 2 pending purchase request(s) that contained it were cancelled." or "" when none.
    public static string CancelledRequestsNote(int cancelled) =>
        cancelled > 0 ? $" {cancelled} pending purchase request(s) that contained it were cancelled." : string.Empty;

    // Trimmed, with runs of spaces inside collapsed to one: "  Steel   Pipe " -> "Steel Pipe".
    public static string CleanText(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // Cleaned, or null when empty (for optional columns).
    public static string? CleanOptional(string? value)
    {
        var text = CleanText(value);
        return text.Length == 0 ? null : text;
    }

    // Comparison key: ignores capital letters and extra spaces.
    public static string Key(string? value) => CleanText(value).ToLowerInvariant();

    // Error message for a required text field, or null if it is fine.
    public static string? CheckRequired(string value, string field, int maxLength) =>
        value.Length == 0 ? $"{field} is required."
        : value.Length > maxLength ? $"{field} can't be longer than {maxLength} characters."
        : null;

    // Error message for an optional text field, or null if it is fine.
    public static string? CheckOptional(string? value, string field, int maxLength) =>
        value is not null && value.Length > maxLength ? $"{field} can't be longer than {maxLength} characters." : null;

    // A date filter: from the start of "from" to the end of "to" (the whole day is included).
    // Throws ArgumentException when "from" is after "to".
    public static (DateTime? From, DateTime? To) DateRange(DateTime? from, DateTime? to)
    {
        var fromDate = from?.Date;
        var toEnd = to?.Date.AddDays(1).AddTicks(-1);
        if (fromDate > toEnd)
            throw new ArgumentException("The start date must be on or before the end date.");
        return (fromDate, toEnd);
    }

    public static bool IsValidEmail(string email) => new EmailAddressAttribute().IsValid(email);

    // True when the database refused a save because of a unique index (SQL Server errors 2601 / 2627).
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    // Saves all pending changes. Returns null on success, or a message safe to show to the user when the
    // database refuses the change (the full error is logged). Other errors, such as the database being
    // unreachable, are not caught here: they reach the web layer's error page.
    public static async Task<string?> TrySaveAsync(IUnitOfWork uow, ILogger logger)
    {
        try
        {
            await uow.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Save failed: the record was changed or removed by someone else.");
            return "This record was changed by someone else at the same time. Please reload the page and try again.";
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Save failed: the database refused the change.");
            return SaveErrorMessage(ex);
        }
    }

    // A message safe to show to the user for a save the database refused.
    public static string SaveErrorMessage(DbUpdateException ex) =>
        (ex.InnerException as SqlException)?.Number switch
        {
            // Unique index (e.g. same SKU, email or name saved at the same moment by someone else).
            2601 or 2627 => "This could not be saved because a record with the same details already exists.",
            // Foreign key or check constraint.
            547 =>
                "This could not be saved because it conflicts with related data. Please check your entries and try again.",
            _ => "The changes could not be saved because of a database error. Please try again.",
        };
}
