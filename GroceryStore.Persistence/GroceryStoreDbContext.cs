using System.Security.Claims;
using System.Text.Json;
using GroceryStore.Domain.Common;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Persistence;

public class GroceryStoreDbContext : IdentityDbContext<ApplicationUser>
{
    // Optional: null outside a web request (e.g. design-time migrations, background jobs), in
    // which case audit entries are still written but with UserId/UserName/IpAddress left blank.
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public GroceryStoreDbContext(DbContextOptions<GroceryStoreDbContext> options, IHttpContextAccessor? httpContextAccessor = null)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<UnitOfMeasure> Units => Set<UnitOfMeasure>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductUnit> ProductUnits => Set<ProductUnit>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceItem> PurchaseInvoiceItems => Set<PurchaseInvoiceItem>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnItem> PurchaseReturnItems => Set<PurchaseReturnItem>();

    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceItem> SalesInvoiceItems => Set<SalesInvoiceItem>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<InventoryCount> InventoryCounts => Set<InventoryCount>();
    public DbSet<InventoryCountItem> InventoryCountItems => Set<InventoryCountItem>();

    public DbSet<CashBox> CashBoxes => Set<CashBox>();
    public DbSet<CashTransaction> CashTransactions => Set<CashTransaction>();
    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<LoyaltyAccount> LoyaltyAccounts => Set<LoyaltyAccount>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();

    public DbSet<ProductDiscount> ProductDiscounts => Set<ProductDiscount>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<RolePermission> RolePermissionEntries => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Must run first: sets up AspNetUsers/Roles/Claims tables.
        base.OnModelCreating(builder);

        // Applies every IEntityTypeConfiguration<T> in this assembly (Configurations/*.cs).
        builder.ApplyConfigurationsFromAssembly(typeof(GroceryStoreDbContext).Assembly);
    }

    public override int SaveChanges()
    {
        var pendingLogs = BuildAuditLogs();
        ApplyAuditInfo();
        if (pendingLogs.Count > 0) AuditLogs.AddRange(pendingLogs);
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var pendingLogs = BuildAuditLogs();
        ApplyAuditInfo();
        if (pendingLogs.Count > 0) AuditLogs.AddRange(pendingLogs);
        return await base.SaveChangesAsync(cancellationToken);
    }

    // Housekeeping columns that every BaseAuditableEntity has; changes to these alone aren't
    // meaningful business changes and shouldn't be logged (they'd fire on every single edit).
    private static readonly HashSet<string> AuditIgnoredProperties = new(StringComparer.Ordinal)
    {
        nameof(BaseAuditableEntity.CreatedAt), nameof(BaseAuditableEntity.CreatedBy),
        nameof(BaseAuditableEntity.UpdatedAt), nameof(BaseAuditableEntity.UpdatedBy),
        nameof(BaseAuditableEntity.IsDeleted)
    };

    /// <summary>
    /// Snapshots pending changes into AuditLog rows. Must run BEFORE ApplyAuditInfo, which
    /// rewrites Deleted entries into Modified+IsDeleted=true (that would otherwise make every
    /// delete look like a plain update by the time we get here).
    /// </summary>
    private List<AuditLog> BuildAuditLogs()
    {
        var httpContext = _httpContextAccessor?.HttpContext;
        var userId = httpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = httpContext?.User?.Identity?.IsAuthenticated == true
            ? (httpContext.User.FindFirstValue(ClaimTypes.Name) ?? httpContext.User.Identity?.Name)
            : null;
        var ipAddress = httpContext?.Connection?.RemoteIpAddress?.ToString();

        var logs = new List<AuditLog>();

        foreach (var entry in ChangeTracker.Entries<BaseAuditableEntity>())
        {
            AuditAction action;
            List<object>? changes = null;

            switch (entry.State)
            {
                case Microsoft.EntityFrameworkCore.EntityState.Added:
                    action = AuditAction.Created;
                    break;

                case Microsoft.EntityFrameworkCore.EntityState.Deleted:
                    action = AuditAction.Deleted;
                    break;

                case Microsoft.EntityFrameworkCore.EntityState.Modified:
                    action = AuditAction.Updated;
                    changes = new List<object>();
                    foreach (var property in entry.Properties)
                    {
                        if (!property.IsModified) continue;
                        if (AuditIgnoredProperties.Contains(property.Metadata.Name)) continue;

                        var oldValue = property.OriginalValue;
                        var newValue = property.CurrentValue;
                        if (Equals(oldValue, newValue)) continue;

                        changes.Add(new { Property = property.Metadata.Name, OldValue = oldValue, NewValue = newValue });
                    }
                    if (changes.Count == 0) continue; // nothing meaningful changed (e.g. only UpdatedAt touched)
                    break;

                default:
                    continue;
            }

            logs.Add(new AuditLog
            {
                Timestamp = DateTime.UtcNow,
                EntityName = entry.Entity.GetType().Name,
                EntityId = entry.Entity.Id,
                EntityDisplayName = GetDisplayName(entry.Entity),
                Action = action,
                Changes = changes is null ? null : JsonSerializer.Serialize(changes),
                UserId = userId,
                UserName = userName,
                IpAddress = ipAddress
            });
        }

        return logs;
    }

    /// <summary>Best-effort human-readable label for an entity, tried in order of likelihood across entity types.</summary>
    private static string? GetDisplayName(object entity)
    {
        var type = entity.GetType();
        foreach (var propName in new[] { "Name", "InvoiceNumber", "ReturnNumber", "FullName", "Title" })
        {
            var prop = type.GetProperty(propName);
            if (prop?.GetValue(entity) is string { Length: > 0 } value)
                return value;
        }
        return null;
    }

    /// <summary>
    /// Stamps CreatedAt/UpdatedAt automatically and converts hard deletes of auditable
    /// entities into soft deletes (IsDeleted = true), so the HasQueryFilter(!IsDeleted)
    /// configured per-entity keeps working transparently.
    /// </summary>
    private void ApplyAuditInfo()
    {
        var entries = ChangeTracker.Entries<BaseAuditableEntity>();

        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case Microsoft.EntityFrameworkCore.EntityState.Added:
                    entry.Entity.CreatedAt = DateTime.UtcNow;
                    break;
                case Microsoft.EntityFrameworkCore.EntityState.Modified:
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    break;
                case Microsoft.EntityFrameworkCore.EntityState.Deleted:
                    entry.State = Microsoft.EntityFrameworkCore.EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    break;
            }
        }
    }
}
