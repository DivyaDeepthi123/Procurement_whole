namespace Procurement.Models.Enums;

//Allowed values for PurchaseOrders.Status
public enum PurchaseOrderStatus
{
    Draft,
    Ordered,
    PartiallyReceived,
    Received,
    Cancelled
}
