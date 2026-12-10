using Microsoft.EntityFrameworkCore.Storage;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Entities;

namespace Procurement.Data.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(
        AppDbContext context,
        IRepository<Role> roles,
        IUserRepository users,
        ICategoryRepository categories,
        ISupplierRepository suppliers,
        IProductRepository products,
        IProductSupplierRepository productSuppliers,
        IPurchaseRequestRepository purchaseRequests,
        IPurchaseOrderRepository purchaseOrders,
        IInventoryTransactionRepository inventoryTransactions)
    {
        _context = context;
        Roles = roles;
        Users = users;
        Categories = categories;
        Suppliers = suppliers;
        Products = products;
        ProductSuppliers = productSuppliers;
        PurchaseRequests = purchaseRequests;
        PurchaseOrders = purchaseOrders;
        InventoryTransactions = inventoryTransactions;
    }

    public IRepository<Role> Roles { get; }
    public IUserRepository Users { get; }
    public ICategoryRepository Categories { get; }
    public ISupplierRepository Suppliers { get; }
    public IProductRepository Products { get; }
    public IProductSupplierRepository ProductSuppliers { get; }
    public IPurchaseRequestRepository PurchaseRequests { get; }
    public IPurchaseOrderRepository PurchaseOrders { get; }
    public IInventoryTransactionRepository InventoryTransactions { get; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        _context.Database.BeginTransactionAsync(cancellationToken);
}
