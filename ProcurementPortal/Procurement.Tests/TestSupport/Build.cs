using Procurement.Models.Entities;

namespace Procurement.Tests.TestSupport;

// Small builders for entities, so each test only spells out the fields it cares about.
internal static class Build
{
    public static int RoleIdOf(string roleName) => roleName switch
    {
        "SystemAdmin" => 1,
        "InventoryAdmin" => 2,
        "Manager" => 3,
        _ => 4,
    };

    public static Role Role(string roleName) => new() { RoleId = RoleIdOf(roleName), RoleName = roleName };

    public static User User(
        int id,
        string role,
        int? managerId = null,
        bool active = true,
        string firstName = "Test",
        string? lastName = null,
        string? email = null)
    {
        var r = Role(role);
        return new User
        {
            UserId = id,
            FirstName = firstName,
            LastName = lastName ?? $"User{id}",
            Username = $"user{id}",
            Email = email ?? $"user{id}@techwave.com",
            PasswordHash = $"hash-of-user{id}",
            Role = r,
            RoleId = r.RoleId,
            ManagerId = managerId,
            IsActive = active,
            CreatedAt = new DateTime(2026, 1, 1),
        };
    }

    public static Category Category(int id, string name, bool active = true) =>
        new() { CategoryId = id, CategoryName = name, IsActive = active };

    public static Supplier Supplier(int id, string name = "Acme", bool active = true) =>
        new() { SupplierId = id, SupplierName = name, IsActive = active, CreatedAt = new DateTime(2026, 1, 1) };

    public static Product Product(
        int id,
        string name = "Laptop",
        string? sku = null,
        int categoryId = 1,
        bool active = true,
        int stock = 0,
        int reorderLevel = 10) =>
        new()
        {
            ProductId = id,
            ProductName = name,
            SKU = sku ?? $"SKU-{id}",
            CategoryId = categoryId,
            Category = Category(categoryId, "General"),
            IsActive = active,
            AvailableQuantity = stock,
            ReorderLevel = reorderLevel,
            CreatedAt = new DateTime(2026, 1, 1),
        };

    public static ProductSupplier Offer(
        int id,
        Product product,
        Supplier supplier,
        decimal price = 10m,
        int stock = 0,
        bool active = true,
        bool preferred = false) =>
        new()
        {
            ProductSupplierId = id,
            ProductId = product.ProductId,
            Product = product,
            SupplierId = supplier.SupplierId,
            Supplier = supplier,
            SupplierPrice = price,
            QuantityInStock = stock,
            IsActive = active,
            IsPreferred = preferred,
        };

    public static PurchaseRequestItem RequestItem(
        int id,
        ProductSupplier offer,
        int quantity,
        decimal? unitPrice = null,
        int issued = 0)
    {
        var price = unitPrice ?? offer.SupplierPrice;
        return new PurchaseRequestItem
        {
            RequestItemId = id,
            ProductId = offer.ProductId,
            Product = offer.Product,
            SupplierId = offer.SupplierId,
            Supplier = offer.Supplier,
            ProductSupplier = offer,
            Quantity = quantity,
            QuantityIssued = issued,
            UnitPrice = price,
            TotalPrice = quantity * price,
        };
    }

    public static PurchaseRequest Request(
        int id,
        User employee,
        string status = "Pending",
        params PurchaseRequestItem[] items)
    {
        var request = new PurchaseRequest
        {
            RequestId = id,
            RequestNumber = $"PR-2026-{id:D4}",
            EmployeeId = employee.UserId,
            Employee = employee,
            Status = status,
            RequiredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
            CreatedAt = new DateTime(2026, 1, 2),
        };
        foreach (var item in items)
        {
            item.RequestId = id;
            request.Items.Add(item);
        }
        request.EstimatedTotal = request.Items.Sum(i => i.TotalPrice);
        return request;
    }

    public static PurchaseOrderItem OrderItem(int id, Product product, int quantity, decimal unitPrice) =>
        new()
        {
            OrderItemId = id,
            ProductId = product.ProductId,
            Product = product,
            QuantityOrdered = quantity,
            UnitPrice = unitPrice,
            TotalPrice = quantity * unitPrice,
        };

    public static PurchaseOrder Order(
        int id,
        Supplier supplier,
        string status = "Ordered",
        params PurchaseOrderItem[] items)
    {
        var order = new PurchaseOrder
        {
            PurchaseOrderId = id,
            OrderNumber = $"PO-2026-{id:D4}",
            SupplierId = supplier.SupplierId,
            Supplier = supplier,
            Status = status,
            CreatedAt = new DateTime(2026, 1, 3),
        };
        foreach (var item in items)
        {
            item.PurchaseOrderId = id;
            order.Items.Add(item);
        }
        order.TotalAmount = order.Items.Sum(i => i.TotalPrice);
        return order;
    }

    public static InventoryTransaction StockIn(int productId, int quantity, int? purchaseOrderId = null) =>
        new()
        {
            ProductId = productId,
            TransactionType = "StockIn",
            Quantity = quantity,
            PurchaseOrderId = purchaseOrderId,
        };
}
