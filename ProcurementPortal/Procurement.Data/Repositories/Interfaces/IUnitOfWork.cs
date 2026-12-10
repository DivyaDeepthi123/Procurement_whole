using Microsoft.EntityFrameworkCore.Storage;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories.Interfaces;

// All repositories over one shared AppDbContext. Changes made through any of them are
// written together by a single SaveChangesAsync call.
public interface IUnitOfWork
{
    IRepository<Role> Roles { get; }
    IUserRepository Users { get; }
    ICategoryRepository Categories { get; }
    ISupplierRepository Suppliers { get; }
    IProductRepository Products { get; }
    IProductSupplierRepository ProductSuppliers { get; }
    IPurchaseRequestRepository PurchaseRequests { get; }
    IPurchaseOrderRepository PurchaseOrders { get; }
    IInventoryTransactionRepository InventoryTransactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // For work that needs several SaveChangesAsync calls to succeed or fail together.
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
