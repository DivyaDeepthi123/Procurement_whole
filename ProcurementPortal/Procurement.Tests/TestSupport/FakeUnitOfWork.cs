using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Tests.TestSupport;

// A mocked IUnitOfWork whose repositories read from in-memory lists.
// Tests add entities to the lists; anything more specific is set up on the repository mocks directly
// (a later Setup overrides the defaults wired here).
internal sealed class FakeUnitOfWork
{
    public Mock<IUnitOfWork> Uow { get; } = new();
    public Mock<IRepository<Role>> Roles { get; } = new();
    public Mock<IUserRepository> Users { get; } = new();
    public Mock<ICategoryRepository> Categories { get; } = new();
    public Mock<ISupplierRepository> Suppliers { get; } = new();
    public Mock<IProductRepository> Products { get; } = new();
    public Mock<IProductSupplierRepository> ProductSuppliers { get; } = new();
    public Mock<IPurchaseRequestRepository> PurchaseRequests { get; } = new();
    public Mock<IPurchaseOrderRepository> PurchaseOrders { get; } = new();
    public Mock<IInventoryTransactionRepository> InventoryTransactions { get; } = new();
    public Mock<IDbContextTransaction> Transaction { get; } = new();

    public List<Role> RoleList { get; } = new()
    {
        Build.Role("SystemAdmin"),
        Build.Role("InventoryAdmin"),
        Build.Role("Manager"),
        Build.Role("Employee"),
    };
    public List<User> UserList { get; } = new();
    public List<Category> CategoryList { get; } = new();
    public List<Supplier> SupplierList { get; } = new();
    public List<Product> ProductList { get; } = new();
    public List<ProductSupplier> OfferList { get; } = new();
    public List<PurchaseRequest> RequestList { get; } = new();
    public List<PurchaseOrder> OrderList { get; } = new();
    public List<InventoryTransaction> TransactionList { get; } = new();

    public IUnitOfWork Object => Uow.Object;

    public FakeUnitOfWork()
    {
        Uow.SetupGet(u => u.Roles).Returns(Roles.Object);
        Uow.SetupGet(u => u.Users).Returns(Users.Object);
        Uow.SetupGet(u => u.Categories).Returns(Categories.Object);
        Uow.SetupGet(u => u.Suppliers).Returns(Suppliers.Object);
        Uow.SetupGet(u => u.Products).Returns(Products.Object);
        Uow.SetupGet(u => u.ProductSuppliers).Returns(ProductSuppliers.Object);
        Uow.SetupGet(u => u.PurchaseRequests).Returns(PurchaseRequests.Object);
        Uow.SetupGet(u => u.PurchaseOrders).Returns(PurchaseOrders.Object);
        Uow.SetupGet(u => u.InventoryTransactions).Returns(InventoryTransactions.Object);
        Uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        Uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Transaction.Object);

        WireList(Roles, RoleList, r => r.RoleId);
        WireList(Users, UserList, u => u.UserId);
        WireList(Categories, CategoryList, c => c.CategoryId);
        WireList(Suppliers, SupplierList, s => s.SupplierId);
        WireList(Products, ProductList, p => p.ProductId);
        WireList(ProductSuppliers, OfferList, o => o.ProductSupplierId);
        WireList(PurchaseRequests, RequestList, r => r.RequestId);
        WireList(PurchaseOrders, OrderList, o => o.PurchaseOrderId);
        WireList(InventoryTransactions, TransactionList, t => t.TransactionId);

        // Users
        Users.Setup(r => r.GetWithDetailsAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => UserList.FirstOrDefault(u => u.UserId == id));
        Users.Setup(r => r.GetAllWithDetailsAsync()).ReturnsAsync(() => UserList.ToList());
        Users.Setup(r => r.GetByUsernameAsync(It.IsAny<string>()))
            .ReturnsAsync((string name) => UserList.FirstOrDefault(u => u.Username == name));
        Users.Setup(r => r.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((string email) => UserList.FirstOrDefault(u => u.Email == email));
        Users.Setup(r => r.EmailExistsAsync(It.IsAny<string>(), It.IsAny<int?>()))
            .ReturnsAsync((string email, int? exclude) =>
                UserList.Any(u => u.Email == email && u.UserId != exclude));
        Users.Setup(r => r.UsernameExistsAsync(It.IsAny<string>(), It.IsAny<int?>()))
            .ReturnsAsync((string name, int? exclude) =>
                UserList.Any(u => u.Username == name && u.UserId != exclude));
        Users.Setup(r => r.GetDirectReportsAsync(It.IsAny<int>()))
            .ReturnsAsync((int managerId) => UserList.Where(u => u.ManagerId == managerId).ToList());
        // A new user gets the next id, like the database identity column.
        Users.Setup(r => r.AddAsync(It.IsAny<User>()))
            .Callback((User u) =>
            {
                u.UserId = UserList.Count == 0 ? 1 : UserList.Max(x => x.UserId) + 1;
                UserList.Add(u);
            })
            .Returns(Task.CompletedTask);

        // Supplier offers
        ProductSuppliers.Setup(r => r.GetWithDetailsAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => OfferList.FirstOrDefault(o => o.ProductSupplierId == id));
        ProductSuppliers.Setup(r => r.GetOfferAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((int productId, int supplierId) =>
                OfferList.FirstOrDefault(o => o.ProductId == productId && o.SupplierId == supplierId));
        ProductSuppliers.Setup(r => r.GetPreferredOffersToClearAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((int productId, int exceptSupplierId) =>
                OfferList.Where(o => o.ProductId == productId && o.IsPreferred && o.SupplierId != exceptSupplierId)
                    .ToList());

        // Requests and orders
        PurchaseRequests.Setup(r => r.GetWithDetailsAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => RequestList.FirstOrDefault(r => r.RequestId == id));
        PurchaseRequests.Setup(r => r.GetByEmployeeAsync(It.IsAny<int>(), It.IsAny<string?>()))
            .ReturnsAsync((int employeeId, string? status) =>
                RequestList.Where(r => r.EmployeeId == employeeId && (status == null || r.Status == status)).ToList());
        PurchaseRequests.Setup(r => r.GetPendingContainingAsync(It.IsAny<int?>(), It.IsAny<int?>()))
            .ReturnsAsync((int? productId, int? supplierId) =>
                RequestList.Where(r => r.Status == "Pending" && r.Items.Any(i =>
                        (productId == null || i.ProductId == productId) && (supplierId == null || i.SupplierId == supplierId)))
                    .ToList());
        PurchaseRequests.Setup(r => r.TryCancelPendingAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<DateTime>()))
            .ReturnsAsync((int id, string reason, DateTime at) =>
            {
                var request = RequestList.FirstOrDefault(r => r.RequestId == id && r.Status == "Pending");
                if (request is null)
                    return false;
                request.Status = "Cancelled";
                request.ApprovalComments = reason;
                request.UpdatedAt = at;
                return true;
            });
        PurchaseOrders.Setup(r => r.GetWithDetailsAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => OrderList.FirstOrDefault(o => o.PurchaseOrderId == id));
        InventoryTransactions.Setup(r => r.GetByPurchaseOrderAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => TransactionList.Where(t => t.PurchaseOrderId == id).ToList());
    }

    // Adds a user and returns it (handy for the logged-in actor).
    public User AddUser(User user)
    {
        UserList.Add(user);
        return user;
    }

    public void SaveThrows(Exception exception) =>
        Uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);

    public void VerifySaved(Times times) =>
        Uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), times);

    public void VerifyCommitted(Times times) =>
        Transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), times);

    // GetByIdAsync, GetAllAsync, FindAsync, AnyAsync, CountAsync and AddAsync over a list.
    private static void WireList<TRepo, T>(Mock<TRepo> repo, List<T> data, Func<T, int> idOf)
        where TRepo : class, IRepository<T>
        where T : class
    {
        repo.Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => data.FirstOrDefault(x => idOf(x) == id));
        repo.Setup(r => r.GetAllAsync()).ReturnsAsync(() => data.ToList());
        repo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> p) => data.Where(p.Compile()).ToList());
        repo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> p) => data.Any(p.Compile()));
        repo.Setup(r => r.CountAsync(It.IsAny<Expression<Func<T, bool>>?>()))
            .ReturnsAsync((Expression<Func<T, bool>>? p) => p is null ? data.Count : data.Count(p.Compile()));
        repo.Setup(r => r.AddAsync(It.IsAny<T>())).Callback((T e) => data.Add(e)).Returns(Task.CompletedTask);
        repo.Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<T>>()))
            .Callback((IEnumerable<T> e) => data.AddRange(e))
            .Returns(Task.CompletedTask);
    }
}
