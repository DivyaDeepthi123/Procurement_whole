using Microsoft.EntityFrameworkCore;
using Procurement.Models.Entities;

namespace Procurement.Data.Context;

/// EF Core context for the Procurement Portal database (see Procurement_Database_Schema.pdf).
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseRequestItem> PurchaseRequestItems => Set<PurchaseRequestItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<ProductSupplier> ProductSuppliers => Set<ProductSupplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. Roles
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles", t => t.HasCheckConstraint(
                "CK_Roles_RoleName", "[RoleName] IN (N'SystemAdmin', N'InventoryAdmin', N'Manager', N'Employee')"));

            // Not IDENTITY: role ids are fixed by the seed data below.
            entity.Property(r => r.RoleId).ValueGeneratedNever();

            entity.Property(r => r.RoleName)
                .HasMaxLength(50)
                .IsRequired();

            // One row per role, created with the database. Never change an existing id.
            entity.HasData(
                new Role { RoleId = 1, RoleName = "SystemAdmin" },
                new Role { RoleId = 2, RoleName = "InventoryAdmin" },
                new Role { RoleId = 3, RoleName = "Manager" },
                new Role { RoleId = 4, RoleName = "Employee" });
        });

        // 2. Users
        modelBuilder.Entity<User>(entity =>
        {
            // Only the SystemAdmin (RoleId 1) has no manager; every other user must have one.
            entity.ToTable("Users", t => t.HasCheckConstraint(
                "CK_Users_Manager",
                "([RoleId] = 1 AND [ManagerId] IS NULL) OR " +
                "([RoleId] <> 1 AND [ManagerId] IS NOT NULL)"));

            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.Username).IsUnique();

            // DEFAULT 1: new users must replace their generated password.
            entity.Property(u => u.MustChangePassword).HasDefaultValue(true).HasSentinel(true);

            // DEFAULT 1. Sentinel = true so EF still sends an explicit 'false'.
            entity.Property(u => u.IsActive).HasDefaultValue(true).HasSentinel(true);

            entity.HasOne(u => u.Role)
                .WithMany(r => r.Users)
                .HasForeignKey(u => u.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            // A manager can't be deleted while users still report to them.
            entity.HasOne(u => u.Manager)
                .WithMany(m => m.DirectReports)
                .HasForeignKey(u => u.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 3. Categories
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");

            entity.HasIndex(c => c.CategoryName).IsUnique();

            entity.Property(c => c.IsActive).HasDefaultValue(true).HasSentinel(true);
        });

        // 4. Suppliers
        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");

            entity.Property(s => s.IsActive).HasDefaultValue(true).HasSentinel(true);
        });

        // 5. Products
        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");

            entity.HasIndex(p => p.SKU).IsUnique();

            entity.Property(p => p.AvailableQuantity).HasDefaultValue(0);
            entity.Property(p => p.ReorderLevel).HasDefaultValue(10).HasSentinel(10);
            entity.Property(p => p.IsActive).HasDefaultValue(true).HasSentinel(true);

            entity.HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 6. PurchaseRequests
        modelBuilder.Entity<PurchaseRequest>(entity =>
        {
            // Pending (or cancelled before review): no approval details.
            // Reviewed (approved, rejected, fulfilled, ...): approver and date are both set.
            var pending = "Pending";
            var cancelled = "Cancelled";
            entity.ToTable("PurchaseRequests", t => t.HasCheckConstraint(
                "CK_PurchaseRequests_Approval",
                $"([ApproverId] IS NULL AND [Status] IN (N'{pending}', N'{cancelled}')) OR " +
                $"([ApproverId] IS NOT NULL AND [Status] <> N'{pending}')"));

            entity.HasIndex(pr => pr.RequestNumber).IsUnique();

            entity.Property(pr => pr.Status)
                .HasMaxLength(30);

            entity.HasOne(pr => pr.Employee)
                .WithMany(u => u.PurchaseRequests)
                .HasForeignKey(pr => pr.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pr => pr.Approver)
                .WithMany(u => u.ApprovedRequests)
                .HasForeignKey(pr => pr.ApproverId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 7. PurchaseRequestItems
        modelBuilder.Entity<PurchaseRequestItem>(entity =>
        {
            entity.ToTable("PurchaseRequestItems");

            entity.Property(i => i.QuantityIssued).HasDefaultValue(0);

            // Items belong to their request: deleting a request removes its items.
            entity.HasOne(i => i.PurchaseRequest)
                .WithMany(pr => pr.Items)
                .HasForeignKey(i => i.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Product)
                .WithMany(p => p.PurchaseRequestItems)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Supplier)
                .WithMany(s => s.PurchaseRequestItems)
                .HasForeignKey(i => i.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            // The chosen supplier must actually offer this product.
            entity.HasOne(i => i.ProductSupplier)
                .WithMany(ps => ps.PurchaseRequestItems)
                .HasForeignKey(i => new { i.ProductId, i.SupplierId })
                .HasPrincipalKey(ps => new { ps.ProductId, ps.SupplierId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 8. InventoryTransactions
        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            // Every movement points at the document that caused it:
            // StockIn  -> the purchase order that was received (Fulfilled); PurchaseRequestId null
            // StockOut -> the purchase request that was approved;          PurchaseOrderId null
            var stockIn = "StockIn";
            var stockOut = "StockOut";
            entity.ToTable("InventoryTransactions", t => t.HasCheckConstraint(
                "CK_InventoryTransactions_Reference",
                $"([TransactionType] = N'{stockIn}' AND [PurchaseOrderId] IS NOT NULL AND [PurchaseRequestId] IS NULL) OR " +
                $"([TransactionType] = N'{stockOut}' AND [PurchaseRequestId] IS NOT NULL AND [PurchaseOrderId] IS NULL)"));

            entity.Property(t => t.TransactionType)
                .HasMaxLength(30)
                .IsRequired();

            entity.HasOne(t => t.Product)
                .WithMany(p => p.InventoryTransactions)
                .HasForeignKey(t => t.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.PerformedByUser)
                .WithMany(u => u.InventoryTransactions)
                .HasForeignKey(t => t.PerformedBy)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.PurchaseOrder)
                .WithMany(po => po.InventoryTransactions)
                .HasForeignKey(t => t.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.PurchaseRequest)
                .WithMany(pr => pr.InventoryTransactions)
                .HasForeignKey(t => t.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.ProductSupplier)
                .WithMany(ps => ps.InventoryTransactions)
                .HasForeignKey(t => t.ProductSupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 9. ProductSuppliers
        modelBuilder.Entity<ProductSupplier>(entity =>
        {
            entity.ToTable("ProductSuppliers");

            // One offer per supplier per product; also the key request items point at.
            entity.HasAlternateKey(ps => new { ps.ProductId, ps.SupplierId });

            // At most one preferred supplier per product.
            entity.HasIndex(ps => ps.ProductId)
                .IsUnique()
                .HasFilter("[IsPreferred] = 1")
                .HasDatabaseName("IX_ProductSuppliers_ProductId_Preferred");

            entity.Property(ps => ps.SupplierPrice).IsRequired();

            // DEFAULT 0 / DEFAULT 1 / DEFAULT GETDATE()
            entity.Property(ps => ps.IsPreferred).HasDefaultValue(false);
            entity.Property(ps => ps.IsActive).HasDefaultValue(true).HasSentinel(true);
            entity.Property(ps => ps.CreatedAt).HasDefaultValueSql("GETDATE()");
            entity.Property(ps => ps.QuantityInStock).HasDefaultValue(0);
            entity.Property(ps => ps.ReorderLevel).HasDefaultValue(10).HasSentinel(10);

            entity.ToTable("ProductSuppliers", t =>
            {
                t.HasCheckConstraint("CK_ProductSuppliers_QuantityInStock", "[QuantityInStock] >= 0");
                t.HasCheckConstraint("CK_ProductSuppliers_ReorderLevel", "[ReorderLevel] >= 0");
            });

            entity.HasOne(ps => ps.Product)
                .WithMany(p => p.ProductSuppliers)
                .HasForeignKey(ps => ps.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(ps => ps.Supplier)
                .WithMany(s => s.ProductSuppliers)
                .HasForeignKey(ps => ps.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 10. PurchaseOrders
        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable("PurchaseOrders");

            entity.HasIndex(po => po.OrderNumber).IsUnique();

            entity.Property(po => po.Status)
                .HasMaxLength(30);

            entity.HasOne(po => po.Supplier)
                .WithMany(s => s.PurchaseOrders)
                .HasForeignKey(po => po.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(po => po.CreatedByUser)
                .WithMany(u => u.PurchaseOrdersCreated)
                .HasForeignKey(po => po.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 11. PurchaseOrderItems
        modelBuilder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.ToTable("PurchaseOrderItems");

            // Items belong to their order: deleting an order removes its items.
            entity.HasOne(i => i.PurchaseOrder)
                .WithMany(po => po.Items)
                .HasForeignKey(i => i.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Product)
                .WithMany(p => p.PurchaseOrderItems)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
