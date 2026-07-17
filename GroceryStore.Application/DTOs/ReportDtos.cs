using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record SalesReportRowDto(DateTime Date, int InvoiceCount, decimal TotalSales, decimal TotalDiscount);
public record SalesByProductRowDto(int ProductId, string ProductName, decimal QuantitySold, decimal TotalRevenue);
public record SalesByCustomerRowDto(int CustomerId, string CustomerName, int InvoiceCount, decimal TotalPurchased);

public record PurchasesBySupplierRowDto(int SupplierId, string SupplierName, int InvoiceCount, decimal TotalPurchased);
public record PurchasesByDateRowDto(DateTime Date, int InvoiceCount, decimal TotalAmount);

public record CurrentStockRowDto(int ProductId, string ProductName, string CategoryName, decimal CurrentStock, decimal StockValue);
public record LowStockRowDto(int ProductId, string ProductName, decimal CurrentStock, decimal MinimumStock);
public record InventoryMovementRowDto(DateTime Date, string ProductName, InventoryTransactionType Type, decimal QuantityChange, decimal BalanceAfter);

public record FinancialSummaryDto(decimal TotalIncome, decimal TotalExpenses, decimal TotalSalesRevenue, decimal TotalPurchaseCost, decimal NetProfit);

public record CustomerStatementDto(int CustomerId, string CustomerName, decimal CurrentBalance, IReadOnlyList<StatementLineDto> Lines);
public record SupplierStatementDto(int SupplierId, string SupplierName, decimal CurrentBalance, IReadOnlyList<StatementLineDto> Lines);

public record ReportDateRangeDto(DateTime From, DateTime To);

public record NotificationDto(int Id, NotificationType Type, string Message, string? ReferenceType, int? ReferenceId, bool IsRead, DateTime CreatedAt);
