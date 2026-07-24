using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace GroceryStore.Persistence.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly GroceryStoreDbContext _context;
    private IDbContextTransaction? _currentTransaction;

    // Lazily instantiated so unused repositories in a given request cost nothing.
    private IGenericRepository<Category>? _categories;
    private IGenericRepository<UnitOfMeasure>? _units;
    private IGenericRepository<Product>? _products;
    private IGenericRepository<ProductUnit>? _productUnits;
    private IGenericRepository<Supplier>? _suppliers;
    private IGenericRepository<Customer>? _customers;
    private IGenericRepository<PurchaseInvoice>? _purchaseInvoices;
    private IGenericRepository<PurchaseReturn>? _purchaseReturns;
    private IGenericRepository<SalesInvoice>? _salesInvoices;
    private IGenericRepository<SalesInvoiceItem>? _salesInvoiceItems;
    private IGenericRepository<SalesReturn>? _salesReturns;
    private IGenericRepository<InventoryTransaction>? _inventoryTransactions;
    private IGenericRepository<InventoryCount>? _inventoryCounts;
    private IGenericRepository<CashBox>? _cashBoxes;
    private IGenericRepository<CashTransaction>? _cashTransactions;
    private IGenericRepository<Expense>? _expenses;
    private IGenericRepository<SupplierPayment>? _supplierPayments;
    private IGenericRepository<CustomerPayment>? _customerPayments;
    private IGenericRepository<Notification>? _notifications;
    private IGenericRepository<Shift>? _shifts;
    private IGenericRepository<LoyaltyAccount>? _loyaltyAccounts;
    private IGenericRepository<LoyaltyTransaction>? _loyaltyTransactions;
    private IGenericRepository<ProductDiscount>? _productDiscounts;
    private IGenericRepository<AuditLog>? _auditLogs;
    private IGenericRepository<OutboxMessage>? _outboxMessages;
    private IGenericRepository<RolePermission>? _rolePermissionEntries;

    public UnitOfWork(GroceryStoreDbContext context)
    {
        _context = context;
    }

    public IGenericRepository<Category> Categories => _categories ??= new GenericRepository<Category>(_context);
    public IGenericRepository<UnitOfMeasure> Units => _units ??= new GenericRepository<UnitOfMeasure>(_context);
    public IGenericRepository<Product> Products => _products ??= new GenericRepository<Product>(_context);
    public IGenericRepository<ProductUnit> ProductUnits => _productUnits ??= new GenericRepository<ProductUnit>(_context);
    public IGenericRepository<Supplier> Suppliers => _suppliers ??= new GenericRepository<Supplier>(_context);
    public IGenericRepository<Customer> Customers => _customers ??= new GenericRepository<Customer>(_context);
    public IGenericRepository<PurchaseInvoice> PurchaseInvoices => _purchaseInvoices ??= new GenericRepository<PurchaseInvoice>(_context);
    public IGenericRepository<PurchaseReturn> PurchaseReturns => _purchaseReturns ??= new GenericRepository<PurchaseReturn>(_context);
    public IGenericRepository<SalesInvoice> SalesInvoices => _salesInvoices ??= new GenericRepository<SalesInvoice>(_context);
    public IGenericRepository<SalesInvoiceItem> SalesInvoiceItems => _salesInvoiceItems ??= new GenericRepository<SalesInvoiceItem>(_context);
    public IGenericRepository<SalesReturn> SalesReturns => _salesReturns ??= new GenericRepository<SalesReturn>(_context);
    public IGenericRepository<InventoryTransaction> InventoryTransactions => _inventoryTransactions ??= new GenericRepository<InventoryTransaction>(_context);
    public IGenericRepository<InventoryCount> InventoryCounts => _inventoryCounts ??= new GenericRepository<InventoryCount>(_context);
    public IGenericRepository<CashBox> CashBoxes => _cashBoxes ??= new GenericRepository<CashBox>(_context);
    public IGenericRepository<CashTransaction> CashTransactions => _cashTransactions ??= new GenericRepository<CashTransaction>(_context);
    public IGenericRepository<Expense> Expenses => _expenses ??= new GenericRepository<Expense>(_context);
    public IGenericRepository<SupplierPayment> SupplierPayments => _supplierPayments ??= new GenericRepository<SupplierPayment>(_context);
    public IGenericRepository<CustomerPayment> CustomerPayments => _customerPayments ??= new GenericRepository<CustomerPayment>(_context);
    public IGenericRepository<Notification> Notifications => _notifications ??= new GenericRepository<Notification>(_context);
    public IGenericRepository<Shift> Shifts => _shifts ??= new GenericRepository<Shift>(_context);
    public IGenericRepository<LoyaltyAccount> LoyaltyAccounts => _loyaltyAccounts ??= new GenericRepository<LoyaltyAccount>(_context);
    public IGenericRepository<LoyaltyTransaction> LoyaltyTransactions => _loyaltyTransactions ??= new GenericRepository<LoyaltyTransaction>(_context);
    public IGenericRepository<ProductDiscount> ProductDiscounts => _productDiscounts ??= new GenericRepository<ProductDiscount>(_context);
    public IGenericRepository<AuditLog> AuditLogs => _auditLogs ??= new GenericRepository<AuditLog>(_context);
    public IGenericRepository<OutboxMessage> OutboxMessages => _outboxMessages ??= new GenericRepository<OutboxMessage>(_context);
    public IGenericRepository<RolePermission> RolePermissionEntries => _rolePermissionEntries ??= new GenericRepository<RolePermission>(_context);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => _context.SaveChangesAsync(cancellationToken);

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        _currentTransaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            if (_currentTransaction != null)
                await _currentTransaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await RollbackTransactionAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (_currentTransaction != null)
            {
                await _currentTransaction.DisposeAsync();
                _currentTransaction = null;
            }
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction != null)
        {
            await _currentTransaction.RollbackAsync(cancellationToken);
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }

    public void Dispose()
    {
        _currentTransaction?.Dispose();
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
