using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Business.Services;

// PurchaseRequest entity -> DTOs, shared by the purchase request, approval and delivery services.
internal static class PurchaseRequestMapper
{
    // Uses Employee and Approver when they are loaded.
    public static PurchaseRequestDto.ListItem ToListItem(PurchaseRequest r) =>
        Fill(r, new PurchaseRequestDto.ListItem());

    // Needs Items loaded with Product, Supplier and ProductSupplier (PurchaseRequests.GetWithDetailsAsync).
    // UnitPrice and TotalPrice are the prices locked when each line was added.
    public static PurchaseRequestDto.Details ToDetails(PurchaseRequest r)
    {
        var details = Fill(r, new PurchaseRequestDto.Details());
        details.Description = r.Description;
        details.ApprovalComments = r.ApprovalComments;
        details.UpdatedAt = r.UpdatedAt;
        details.Items = r.Items
            .OrderBy(i => i.Product.ProductName)
            .Select(i => new PurchaseRequestDto.ItemDetails
            {
                RequestItemId = i.RequestItemId,
                ProductSupplierId = i.ProductSupplier.ProductSupplierId,
                ProductId = i.ProductId,
                ProductName = i.Product.ProductName,
                SupplierId = i.SupplierId,
                SupplierName = i.Supplier.SupplierName,
                Quantity = i.Quantity,
                QuantityIssued = i.QuantityIssued,
                UnitPrice = i.UnitPrice,
                TotalPrice = i.TotalPrice
            })
            .ToList();
        return details;
    }

    // Fills the list fields of any list-row DTO (ListItem or a type built on it).
    public static T Fill<T>(PurchaseRequest r, T item) where T : PurchaseRequestDto.ListItem
    {
        item.RequestId = r.RequestId;
        item.RequestNumber = r.RequestNumber;
        item.EmployeeId = r.EmployeeId;
        item.EmployeeName = r.Employee?.FullName ?? string.Empty;
        item.Status = r.Status;
        item.RequiredDate = r.RequiredDate;
        item.EstimatedTotal = r.EstimatedTotal;
        item.ApproverName = r.Approver?.FullName;
        item.CreatedAt = r.CreatedAt;
        return item;
    }
}
