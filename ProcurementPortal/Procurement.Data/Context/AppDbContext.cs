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
    public DbSet<ApprovalHistory> ApprovalHistory => Set<ApprovalHistory>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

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

            entity.Property(r => r.RoleName)
                .HasConversion<string>()
                .HasMaxLength(50)
                .IsRequired();
        });

        // 2. Users
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");

            entity.HasIndex(u => u.Email).IsUnique();

            // DEFAULT 1. Sentinel = true so EF still sends an explicit 'false'.
            entity.Property(u => u.IsActive).HasDefaultValue(true).HasSentinel(true);

            entity.HasOne(u => u.Role)
                .WithMany(r => r.Users)
                .HasForeignKey(u => u.RoleId)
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

            entity.HasOne(p => p.Supplier)
                .WithMany(s => s.Products)
                .HasForeignKey(p => p.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 6. PurchaseRequests
        modelBuilder.Entity<PurchaseRequest>(entity =>
        {
            entity.ToTable("PurchaseRequests");

            entity.HasIndex(pr => pr.RequestNumber).IsUnique();

            entity.Property(pr => pr.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.HasOne(pr => pr.Employee)
                .WithMany(u => u.PurchaseRequests)
                .HasForeignKey(pr => pr.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 7. PurchaseRequestItems
        modelBuilder.Entity<PurchaseRequestItem>(entity =>
        {
            entity.ToTable("PurchaseRequestItems");

            // Items belong to their request: deleting a request removes its items.
            entity.HasOne(i => i.PurchaseRequest)
                .WithMany(pr => pr.Items)
                .HasForeignKey(i => i.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Product)
                .WithMany(p => p.PurchaseRequestItems)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 8. ApprovalHistory
        modelBuilder.Entity<ApprovalHistory>(entity =>
        {
            entity.ToTable("ApprovalHistory");

            entity.Property(a => a.Action)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.HasOne(a => a.PurchaseRequest)
                .WithMany(pr => pr.ApprovalHistory)
                .HasForeignKey(a => a.RequestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Approver)
                .WithMany(u => u.ApprovalActions)
                .HasForeignKey(a => a.ApproverId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 9. InventoryTransactions
        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.ToTable("InventoryTransactions");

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
        });
    }
}
