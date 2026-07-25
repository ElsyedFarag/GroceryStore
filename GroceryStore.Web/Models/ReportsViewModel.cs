using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class ReportsViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    public IReadOnlyList<SalesReportRowDto> DailySales { get; set; } = Array.Empty<SalesReportRowDto>();
    public IReadOnlyList<SalesByProductRowDto> SalesByProduct { get; set; } = Array.Empty<SalesByProductRowDto>();
    public IReadOnlyList<SalesByCustomerRowDto> SalesByCustomer { get; set; } = Array.Empty<SalesByCustomerRowDto>();
    public IReadOnlyList<CashierPerformanceRowDto> CashierPerformance { get; set; } = Array.Empty<CashierPerformanceRowDto>();
    public IReadOnlyList<PurchasesBySupplierRowDto> PurchasesBySupplier { get; set; } = Array.Empty<PurchasesBySupplierRowDto>();
    public IReadOnlyList<PurchasesByDateRowDto> PurchasesByDate { get; set; } = Array.Empty<PurchasesByDateRowDto>();
    public IReadOnlyList<CurrentStockRowDto> CurrentStock { get; set; } = Array.Empty<CurrentStockRowDto>();
    public IReadOnlyList<LowStockRowDto> LowStock { get; set; } = Array.Empty<LowStockRowDto>();
    public FinancialSummaryDto FinancialSummary { get; set; } = new(0, 0, 0, 0, 0);
}
