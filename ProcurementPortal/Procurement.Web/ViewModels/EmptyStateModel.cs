namespace Procurement.Web.ViewModels;

// Model of the _EmptyState partial, shown instead of an empty table.
public record EmptyStateModel(string Title, string? Message, string? ActionText = null, string? ActionUrl = null);
