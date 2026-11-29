using System.Text.Json;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace InventoryApi.Data;

public class AppDbContext : DbContext
{
    private readonly ICurrentUser _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser) : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBatch> ProductBatches => Set<ProductBatch>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<StockTake> StockTakes => Set<StockTake>();
    public DbSet<StockTakeLine> StockTakeLines => Set<StockTakeLine>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Sku).IsUnique();
            e.HasIndex(p => p.Barcode).IsUnique();   // NULL barcodes are allowed many times
            e.Property(p => p.UnitPrice).HasPrecision(18, 2);
            e.Property(p => p.CostPrice).HasPrecision(18, 2);

            e.HasOne(p => p.Category).WithMany(c => c.Products)
             .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Supplier).WithMany(s => s.Products)
             .HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ProductBatch>(e =>
        {
            e.HasIndex(b => new { b.ProductId, b.BatchNumber }).IsUnique();
            e.HasIndex(b => b.ExpiryDate);
            e.HasOne(b => b.Product).WithMany(p => p.Batches)
             .HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StockTransaction>(e =>
        {
            e.HasIndex(t => t.CreatedAt);
            e.HasIndex(t => new { t.ReferenceType, t.ReferenceId });

            e.HasOne(t => t.Product).WithMany(p => p.Transactions)
             .HasForeignKey(t => t.ProductId).OnDelete(DeleteBehavior.Cascade);

            e.HasOne(t => t.Batch).WithMany()
             .HasForeignKey(t => t.BatchId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PurchaseOrder>(e =>
        {
            e.HasIndex(p => p.Number).IsUnique();
            e.HasOne(p => p.Supplier).WithMany()
             .HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseOrderLine>(e =>
        {
            e.Property(l => l.UnitCost).HasPrecision(18, 2);
            e.HasOne(l => l.PurchaseOrder).WithMany(p => p.Lines)
             .HasForeignKey(l => l.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Product).WithMany()
             .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesOrder>(e =>
        {
            e.HasIndex(s => s.Number).IsUnique();
            e.Property(s => s.DiscountAmount).HasPrecision(18, 2);
            e.Property(s => s.TaxRate).HasPrecision(5, 2);
            e.HasOne(s => s.Customer).WithMany()
             .HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SalesOrderLine>(e =>
        {
            e.Property(l => l.UnitPrice).HasPrecision(18, 2);
            e.Property(l => l.UnitCost).HasPrecision(18, 2);
            e.HasOne(l => l.SalesOrder).WithMany(s => s.Lines)
             .HasForeignKey(l => l.SalesOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Product).WithMany()
             .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Invoice>(e =>
        {
            e.HasIndex(i => i.Number).IsUnique();
            e.HasIndex(i => i.SalesOrderId).IsUnique();
            e.Property(i => i.SubTotal).HasPrecision(18, 2);
            e.Property(i => i.DiscountAmount).HasPrecision(18, 2);
            e.Property(i => i.TaxRate).HasPrecision(5, 2);
            e.Property(i => i.TaxAmount).HasPrecision(18, 2);
            e.Property(i => i.Total).HasPrecision(18, 2);
            e.Property(i => i.AmountPaid).HasPrecision(18, 2);

            e.HasOne(i => i.SalesOrder).WithOne(s => s.Invoice)
             .HasForeignKey<Invoice>(i => i.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Customer).WithMany()
             .HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(18, 2);
            e.HasOne(p => p.Invoice).WithMany(i => i.Payments)
             .HasForeignKey(p => p.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StockTake>(e =>
        {
            e.HasIndex(s => s.Number).IsUnique();
        });

        modelBuilder.Entity<StockTakeLine>(e =>
        {
            e.HasOne(l => l.StockTake).WithMany(s => s.Lines)
             .HasForeignKey(l => l.StockTakeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Product).WithMany()
             .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Batch).WithMany()
             .HasForeignKey(l => l.BatchId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Alert>(e =>
        {
            e.HasIndex(a => new { a.Type, a.ProductId, a.BatchId });
            e.HasOne(a => a.Product).WithMany()
             .HasForeignKey(a => a.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Batch).WithMany()
             .HasForeignKey(a => a.BatchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => new { a.EntityName, a.EntityId });
            e.HasIndex(a => a.Username);
        });
    }

    // ===================== AUDIT LOG (automatic) =====================

    private static readonly HashSet<Type> NotAudited = new()
    {
        typeof(AuditLog), typeof(RefreshToken), typeof(Alert), typeof(StockTransaction)
    };

    private static readonly HashSet<string> IgnoredProperties = new()
    {
        "LastLoginAt", "FailedLoginCount"
    };

    private sealed class PendingAudit
    {
        public EntityEntry Entry { get; init; } = null!;
        public string Action { get; init; } = string.Empty;
        public string EntityName { get; init; } = string.Empty;
        public string? EntityId { get; init; }
        public string? OldValues { get; init; }
        public string? NewValues { get; init; }
    }

    private List<PendingAudit> CollectAudits()
    {
        ChangeTracker.DetectChanges();
        var result = new List<PendingAudit>();

        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            if (NotAudited.Contains(entry.Entity.GetType())) continue;
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();

            foreach (var property in entry.Properties)
            {
                var name = property.Metadata.Name;
                if (IgnoredProperties.Contains(name)) continue;

                switch (entry.State)
                {
                    case EntityState.Added:
                        newValues[name] = Mask(name, property.CurrentValue);
                        break;
                    case EntityState.Deleted:
                        oldValues[name] = Mask(name, property.OriginalValue);
                        break;
                    case EntityState.Modified:
                        if (property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
                        {
                            oldValues[name] = Mask(name, property.OriginalValue);
                            newValues[name] = Mask(name, property.CurrentValue);
                        }
                        break;
                }
            }

            if (entry.State == EntityState.Modified && newValues.Count == 0) continue;

            result.Add(new PendingAudit
            {
                Entry = entry,
                Action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Deleted => "Delete",
                    _ => "Update"
                },
                EntityName = entry.Entity.GetType().Name,
                EntityId = entry.State == EntityState.Added ? null : entry.Property("Id").CurrentValue?.ToString(),
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null
            });
        }

        return result;
    }

    private static object? Mask(string propertyName, object? value) =>
        propertyName == "PasswordHash" ? "***" : value;

    private List<AuditLog> BuildAuditLogs(List<PendingAudit> pending) =>
        pending.Select(p => new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            UserId = _currentUser.UserId,
            Username = _currentUser.Username,
            Action = p.Action,
            EntityName = p.EntityName,
            EntityId = p.EntityId ?? p.Entry.Property("Id").CurrentValue?.ToString(),
            OldValues = p.OldValues,
            NewValues = p.NewValues,
            IpAddress = _currentUser.IpAddress
        }).ToList();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var pending = CollectAudits();
        var count = base.SaveChanges(acceptAllChangesOnSuccess);

        if (pending.Count > 0)
        {
            AuditLogs.AddRange(BuildAuditLogs(pending));
            base.SaveChanges(acceptAllChangesOnSuccess);
        }

        return count;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var pending = CollectAudits();
        var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        if (pending.Count > 0)
        {
            AuditLogs.AddRange(BuildAuditLogs(pending));
            await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        return count;
    }
}
