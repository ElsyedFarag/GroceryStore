using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record SalesReportRowDto(DateTime Date, int InvoiceCount, decimal TotalSales, decimal TotalDiscount);
public record SalesByProductRowDto(int ProductId, string ProductName, decimal QuantitySold, decimal TotalRevenue);
public record SalesByCustomerRowDto(int CustomerId, string CustomerName, int InvoiceCount, decimal TotalPurchased);

/// <summary>
/// One cashier's performance over the report's date range. CashierName is left blank here
/// (Application layer has no access to ASP.NET Identity) - ReportsController fills it in via
/// UserManager after calling GetCashierPerformanceAsync, the same way ShiftsController already
/// resolves cashier display names.
/// </summary>
public record CashierPerformanceRowDto(
    string CashierId,
    string CashierName,
    int InvoiceCount,
    decimal TotalSales,
    decimal AverageInvoiceValue,
    decimal TotalDiscountGiven);

public record PurchasesBySupplierRowDto(int SupplierId, string SupplierName, int InvoiceCount, decimal TotalPurchased);
public record PurchasesByDateRowDto(DateTime Date, int InvoiceCount, decimal TotalAmount);

public record CurrentStockRowDto(int ProductId, string ProductName, string CategoryName, decimal CurrentStock, decimal StockValue);
public record LowStockRowDto(int ProductId, string ProductName, decimal CurrentStock, decimal MinimumStock);
public record InventoryMovementRowDto(DateTime Date, string ProductName, InventoryTransactionType Type, decimal QuantityChange, decimal BalanceAfter);

public record FinancialSummaryDto(decimal TotalIncome, decimal TotalExpenses, decimal TotalSalesRevenue, decimal TotalPurchaseCost, decimal NetProfit);

public record CustomerStatementDto(int CustomerId, string CustomerName, decimal CurrentBalance, IReadOnlyList<StatementLineDto> Lines);
public record SupplierStatementDto(int SupplierId, string SupplierName, decimal CurrentBalance, IReadOnlyList<StatementLineDto> Lines);

public record ReportDateRangeDto(DateTime From, DateTime To);

/// <summary>
/// Flat snapshot of everything shown on the Reports/Index screen for a given date range,
/// used solely to hand data to IReportExportService (PDF/Excel generation) without that
/// service having to depend on IReportService directly.
/// </summary>
public record ReportsExportDto(
    string StoreName,
    DateTime From,
    DateTime To,
    IReadOnlyList<SalesReportRowDto> DailySales,
    IReadOnlyList<SalesByProductRowDto> SalesByProduct,
    IReadOnlyList<SalesByCustomerRowDto> SalesByCustomer,
    IReadOnlyList<PurchasesBySupplierRowDto> PurchasesBySupplier,
    IReadOnlyList<PurchasesByDateRowDto> PurchasesByDate,
    IReadOnlyList<CurrentStockRowDto> CurrentStock,
    IReadOnlyList<LowStockRowDto> LowStock,
    FinancialSummaryDto FinancialSummary,
    IReadOnlyList<CashierPerformanceRowDto>? CashierPerformance = null);

public record NotificationDto(int Id, NotificationType Type, string Message, string? ReferenceType, int? ReferenceId, bool IsRead, DateTime CreatedAt);
