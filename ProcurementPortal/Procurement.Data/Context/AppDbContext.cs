using Microsoft.EntityFrameworkCore;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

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

    // A role's RoleId is the number set on its RoleName enum value (SystemAdmin = 1, ... Employee = 4).
    public static int RoleIdOf(RoleName role) => (int)role;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. Roles
        modelBuilder.Entity<Role>(entity =>
        {
            // CHECK constraint generated from the RoleName enum so the two never drift apart.
            var allowedRoles = string.Join(", ", Enum.GetNames<RoleName>().Select(n => $"N'{n}'"));
            entity.ToTable("Roles", t => t.HasCheckConstraint(
                "CK_Roles_RoleName", $"[RoleName] IN ({allowedRoles})"));

            // Not IDENTITY: role ids are set manually from the RoleName enum.
            entity.Property(r => r.RoleId).ValueGeneratedNever();

            entity.Property(r => r.RoleName)
                .HasConversion<string>()
                .HasMaxLength(50)
                .IsRequired();

            // One row per RoleName, created with the database.
            entity.HasData(Enum.GetValues<RoleName>()
                .Select(r => new Role { RoleId = RoleIdOf(r), RoleName = r }));
        });

        // 2. Users
        modelBuilder.Entity<User>(entity =>
        {
            // Only the SystemAdmin has no manager; every other user must have one.
            var systemAdminRoleId = RoleIdOf(RoleName.SystemAdmin);
            entity.ToTable("Users", t => t.HasCheckConstraint(
                "CK_Users_Manager",
                $"([RoleId] = {systemAdminRoleId} AND [ManagerId] IS NULL) OR " +
                $"([RoleId] <> {systemAdminRoleId} AND [ManagerId] IS NOT NULL)"));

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
            var pending = nameof(RequestStatus.Pending);
            var cancelled = nameof(RequestStatus.Cancelled);
            entity.ToTable("PurchaseRequests", t => t.HasCheckConstraint(
                "CK_PurchaseRequests_Approval",
                $"([ApproverId] IS NULL AND [ApprovalDate] IS NULL AND [Status] IN (N'{pending}', N'{cancelled}')) OR " +
                $"([ApproverId] IS NOT NULL AND [ApprovalDate] IS NOT NULL AND [Status] <> N'{pending}')"));

            entity.HasIndex(pr => pr.RequestNumber).IsUnique();

            entity.Property(pr => pr.Status)
                .HasConversion<string>()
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
            // StockIn  -> PurchaseOrderId required,   PurchaseRequestId null
            // StockOut -> PurchaseRequestId required, PurchaseOrderId null
            var stockIn = nameof(TransactionType.StockIn);
            var stockOut = nameof(TransactionType.StockOut);
            entity.ToTable("InventoryTransactions", t => t.HasCheckConstraint(
                "CK_InventoryTransactions_Reference",
                $"([TransactionType] = N'{stockIn}' AND [PurchaseOrderId] IS NOT NULL AND [PurchaseRequestId] IS NULL) OR " +
                $"([TransactionType] = N'{stockOut}' AND [PurchaseRequestId] IS NOT NULL AND [PurchaseOrderId] IS NULL)"));

            entity.Property(t => t.TransactionType)
                .HasConversion<string>()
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
                .HasConversion<string>()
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

            entity.Property(i => i.QuantityReceived).HasDefaultValue(0);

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
