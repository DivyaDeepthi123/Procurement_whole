using Procurement.Models.DTOs;

namespace Procurement.Web.ViewModels;

// Model of the _RequestTable partial, shared by every purchase request list.
public record RequestTableModel(
    IEnumerable<PurchaseRequestDto.ListItem> Items,
    Func<PurchaseRequestDto.ListItem, string?>? DetailsUrl = null,
    bool ShowEmployee = true,
    bool ShowApprover = true);
