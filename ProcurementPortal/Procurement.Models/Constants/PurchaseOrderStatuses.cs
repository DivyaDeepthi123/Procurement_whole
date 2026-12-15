namespace Procurement.Models.Constants;

// Allowed values for PurchaseOrders.Status. Allowed changes: Ordered -> Fulfilled, Ordered -> Cancelled.
public static class PurchaseOrderStatuses
{
    public const string Ordered = "Ordered";
    public const string Fulfilled = "Fulfilled";
    public const string Cancelled = "Cancelled";
}
