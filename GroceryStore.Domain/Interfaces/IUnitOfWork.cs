using GroceryStore.Domain.Entities;

namespace GroceryStore.Domain.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IGenericRepository<Category> Categories { get; }
    IGenericRepository<UnitOfMeasure> Units { get; }
    IGenericRepository<Product> Products { get; }
    IGenericRepository<ProductUnit> ProductUnits { get; }
    IGenericRepository<Supplier> Suppliers { get; }
    IGenericRepository<Customer> Customers { get; }
    IGenericRepository<PurchaseInvoice> PurchaseInvoices { get; }
    IGenericRepository<PurchaseReturn> PurchaseReturns { get; }
    IGenericRepository<SalesInvoice> SalesInvoices { get; }
    IGenericRepository<SalesInvoiceItem> SalesInvoiceItems { get; }
    IGenericRepository<SalesReturn> SalesReturns { get; }
    IGenericRepository<InventoryTransaction> InventoryTransactions { get; }
    IGenericRepository<InventoryCount> InventoryCounts { get; }
    IGenericRepository<CashBox> CashBoxes { get; }
    IGenericRepository<CashTransaction> CashTransactions { get; }
    IGenericRepository<Expense> Expenses { get; }
    IGenericRepository<SupplierPayment> SupplierPayments { get; }
    IGenericRepository<CustomerPayment> CustomerPayments { get; }
    IGenericRepository<Notification> Notifications { get; }
    IGenericRepository<Shift> Shifts { get; }
    IGenericRepository<LoyaltyAccount> LoyaltyAccounts { get; }
    IGenericRepository<LoyaltyTransaction> LoyaltyTransactions { get; }
    IGenericRepository<ProductDiscount> ProductDiscounts { get; }
    IGenericRepository<AuditLog> AuditLogs { get; }
    IGenericRepository<OutboxMessage> OutboxMessages { get; }
    IGenericRepository<RolePermission> RolePermissionEntries { get; }

    /// <summary>Persists all changes tracked in this unit of work in a single transaction.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Begins an explicit DB transaction for multi-step workflows (e.g. approving a purchase invoice).</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}
