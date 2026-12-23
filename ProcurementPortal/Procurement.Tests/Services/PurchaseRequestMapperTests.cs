using Procurement.Business.Services;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class PurchaseRequestMapperTests
{
    [Fact]
    public void ToListItem_MapsEmployeeAndApprover()
    {
        var employee = Build.User(10, "Employee", firstName: "Ravi", lastName: "Kumar");
        var request = Build.Request(1, employee, "Approved");
        request.Approver = Build.User(5, "Manager", firstName: "Mia", lastName: "Lee");

        var item = PurchaseRequestMapper.ToListItem(request);

        Assert.Equal("Ravi Kumar", item.EmployeeName);
        Assert.Equal("Mia Lee", item.ApproverName);
        Assert.Equal("Approved", item.Status);
    }

    [Fact]
    public void ToListItem_WithoutNavigations_UsesEmptyAndNull()
    {
        var request = Build.Request(1, Build.User(10, "Employee"));
        request.Employee = null!;

        var item = PurchaseRequestMapper.ToListItem(request);

        Assert.Equal(string.Empty, item.EmployeeName);
        Assert.Null(item.ApproverName);
    }

    [Fact]
    public void ToDetails_SortsItemsByProductNameAndKeepsLockedPrices()
    {
        var acme = Build.Supplier(1, "Acme");
        var zebra = Build.Offer(100, Build.Product(1, "Zebra Pen"), acme, price: 2m);
        var apple = Build.Offer(101, Build.Product(2, "Apple Pen"), acme, price: 3m);
        var request = Build.Request(1, Build.User(10, "Employee"), "Pending",
            Build.RequestItem(1, zebra, 4, unitPrice: 1.5m),
            Build.RequestItem(2, apple, 1));
        request.Description = "desk";
        request.ApprovalComments = "fine";

        var details = PurchaseRequestMapper.ToDetails(request);

        Assert.Equal(new[] { "Apple Pen", "Zebra Pen" }, details.Items.Select(i => i.ProductName));
        Assert.Equal(1.5m, details.Items[1].UnitPrice);
        Assert.Equal(6m, details.Items[1].TotalPrice);
        Assert.Equal(100, details.Items[1].ProductSupplierId);
        Assert.Equal("desk", details.Description);
        Assert.Equal("fine", details.ApprovalComments);
    }
}
