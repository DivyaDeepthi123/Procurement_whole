namespace Procurement.Models.Enums;

//Allowed values for PurchaseRequests.Status
public enum RequestStatus
{
    Pending,
    Approved,
    Rejected,
    PartiallyFulfilled, // some items issued
    Fulfilled,          // all items issued
    Cancelled           // withdrawn by the employee
}
