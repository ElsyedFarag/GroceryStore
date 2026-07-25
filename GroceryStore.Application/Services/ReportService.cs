using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ReportService : IReportService
{
    private readonly IUnitOfWork _uow;

    public ReportService(IUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<IReadOnlyList<SalesReportRowDto>> GetDailySalesAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.Date >= range.From && s.Date <= range.To)
            .ToListAsync(ct);

        return invoices
            .GroupBy(s => s.Date.Date)
            .Select(g => new SalesReportRowDto(g.Key, g.Count(), g.Sum(s => s.TotalAmount), g.Sum(s => s.Discount)))
            .OrderBy(r => r.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<SalesReportRowDto>> GetMonthlySalesAsync(int year, CancellationToken ct = default)
    {
        var invoices = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.Date.Year == year)
            .ToListAsync(ct);

        return invoices
            .GroupBy(s => new DateTime(s.Date.Year, s.Date.Month, 1))
            .Select(g => new SalesReportRowDto(g.Key, g.Count(), g.Sum(s => s.TotalAmount), g.Sum(s => s.Discount)))
            .OrderBy(r => r.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<SalesByProductRowDto>> GetSalesByProductAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var items = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.Date >= range.From && s.Date <= range.To)
            .SelectMany(s => s.Items)
            .Select(i => new { i.ProductId, i.Product.Name, i.Quantity, i.Total })
            .ToListAsync(ct);

        return items
            .GroupBy(i => new { i.ProductId, i.Name })
            .Select(g => new SalesByProductRowDto(g.Key.ProductId, g.Key.Name, g.Sum(i => i.Quantity), g.Sum(i => i.Total)))
            .OrderByDescending(r => r.TotalRevenue)
            .ToList();
    }

    public async Task<IReadOnlyList<SalesByCustomerRowDto>> GetSalesByCustomerAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.CustomerId != null && s.Date >= range.From && s.Date <= range.To)
            .Select(s => new { s.CustomerId, CustomerName = s.Customer!.Name, s.TotalAmount })
            .ToListAsync(ct);

        return invoices
            .GroupBy(s => new { s.CustomerId, s.CustomerName })
            .Select(g => new SalesByCustomerRowDto(g.Key.CustomerId!.Value, g.Key.CustomerName, g.Count(), g.Sum(s => s.TotalAmount)))
            .OrderByDescending(r => r.TotalPurchased)
            .ToList();
    }

    public async Task<IReadOnlyList<CashierPerformanceRowDto>> GetCashierPerformanceAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.CashierId != null && s.Date >= range.From && s.Date <= range.To)
            .Select(s => new { s.CashierId, s.TotalAmount, s.Discount })
            .ToListAsync(ct);

        return invoices
            .GroupBy(s => s.CashierId!)
            .Select(g => new CashierPerformanceRowDto(
                g.Key,
                CashierName: g.Key, // resolved to a real display name by ReportsController via UserManager
                g.Count(),
                g.Sum(s => s.TotalAmount),
                g.Count() > 0 ? Math.Round(g.Sum(s => s.TotalAmount) / g.Count(), 2) : 0,
                g.Sum(s => s.Discount)))
            .OrderByDescending(r => r.TotalSales)
            .ToList();
    }

    public async Task<IReadOnlyList<PurchasesBySupplierRowDto>> GetPurchasesBySupplierAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.PurchaseInvoices.Query()
            .Where(p => p.Status == InvoiceStatus.Approved && p.Date >= range.From && p.Date <= range.To)
            .Select(p => new { p.SupplierId, p.Supplier.Name, p.TotalAmount })
            .ToListAsync(ct);

        return invoices
            .GroupBy(p => new { p.SupplierId, p.Name })
            .Select(g => new PurchasesBySupplierRowDto(g.Key.SupplierId, g.Key.Name, g.Count(), g.Sum(p => p.TotalAmount)))
            .OrderByDescending(r => r.TotalPurchased)
            .ToList();
    }

    public async Task<IReadOnlyList<PurchasesByDateRowDto>> GetPurchasesByDateAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.PurchaseInvoices.Query()
            .Where(p => p.Status == InvoiceStatus.Approved && p.Date >= range.From && p.Date <= range.To)
            .ToListAsync(ct);

        return invoices
            .GroupBy(p => p.Date.Date)
            .Select(g => new PurchasesByDateRowDto(g.Key, g.Count(), g.Sum(p => p.TotalAmount)))
            .OrderBy(r => r.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<CurrentStockRowDto>> GetCurrentStockAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Where(p => p.IsActive)
            .Select(p => new { p.Id, p.Name, CategoryName = p.Category.Name, p.CurrentStock, p.PurchasePrice })
            .ToListAsync(ct);

        return products
            .Select(p => new CurrentStockRowDto(p.Id, p.Name, p.CategoryName, p.CurrentStock, p.CurrentStock * p.PurchasePrice))
            .OrderBy(r => r.ProductName)
            .ToList();
    }

    public async Task<IReadOnlyList<LowStockRowDto>> GetLowStockReportAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .Select(p => new LowStockRowDto(p.Id, p.Name, p.CurrentStock, p.MinimumStock))
            .ToListAsync(ct);

        return products;
    }

    public async Task<IReadOnlyList<InventoryMovementRowDto>> GetInventoryMovementAsync(ReportDateRangeDto range, int? productId = null, CancellationToken ct = default)
    {
        var query = _uow.InventoryTransactions.Query()
            .Include(t => t.Product)
            .Where(t => t.Date >= range.From && t.Date <= range.To);

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);

        var transactions = await query.OrderBy(t => t.Date).ToListAsync(ct);

        return transactions
            .Select(t => new InventoryMovementRowDto(t.Date, t.Product.Name, t.Type, t.QuantityChange, t.StockBalanceAfter))
            .ToList();
    }

    public async Task<FinancialSummaryDto> GetFinancialSummaryAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var salesRevenueGross = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.Date >= range.From && s.Date <= range.To)
            .SumAsync(s => (decimal?)s.TotalAmount, ct) ?? 0;

        var purchaseCostGross = await _uow.PurchaseInvoices.Query()
            .Where(p => p.Status == InvoiceStatus.Approved && p.Date >= range.From && p.Date <= range.To)
            .SumAsync(p => (decimal?)p.TotalAmount, ct) ?? 0;

        // Returns must reduce revenue/cost, or profit is systematically overstated whenever
        // customers return goods (or the store returns goods to a supplier) within the period.
        var salesReturns = await _uow.SalesReturns.Query()
            .Where(r => r.Date >= range.From && r.Date <= range.To)
            .SumAsync(r => (decimal?)r.TotalAmount, ct) ?? 0;

        var purchaseReturns = await _uow.PurchaseReturns.Query()
            .Where(r => r.Date >= range.From && r.Date <= range.To)
            .SumAsync(r => (decimal?)r.TotalAmount, ct) ?? 0;

        var salesRevenue = salesRevenueGross - salesReturns;
        var purchaseCost = purchaseCostGross - purchaseReturns;

        var expenses = await _uow.Expenses.Query()
            .Where(e => e.Date >= range.From && e.Date <= range.To)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0;

        var cashIncome = await _uow.CashTransactions.Query()
            .Where(t => t.Type == CashTransactionType.Income && t.Date >= range.From && t.Date <= range.To)
            .SumAsync(t => (decimal?)t.Amount, ct) ?? 0;

        var netProfit = salesRevenue - purchaseCost - expenses;

        return new FinancialSummaryDto(cashIncome, expenses, salesRevenue, purchaseCost, netProfit);
    }
}
