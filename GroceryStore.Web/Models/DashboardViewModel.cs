using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class DashboardViewModel
{
    // Today's KPIs
    public decimal TodaySales { get; set; }
    public int TodayInvoiceCount { get; set; }
    public decimal TodayAverageInvoiceValue => TodayInvoiceCount > 0 ? TodaySales / TodayInvoiceCount : 0;
    public decimal TodayRefunds { get; set; }
    
    // Cash & Balance
    public decimal CashBoxBalance { get; set; }
    public decimal TotalCustomerDebt { get; set; }
    public decimal TotalSupplierBalance { get; set; }
    
    // Inventory
    public int TotalProducts { get; set; }
    public int ActiveProducts { get; set; }
    public int LowStockCount { get; set; }
    public decimal TotalInventoryValue { get; set; }
    
    // Notifications & Alerts
    public IReadOnlyList<LowStockRowDto> LowStockProducts { get; set; } = Array.Empty<LowStockRowDto>();
    public IReadOnlyList<NotificationDto> Notifications { get; set; } = Array.Empty<NotificationDto>();
    
    // Charts Data
    public IReadOnlyList<SalesReportRowDto> Last7DaysSales { get; set; } = Array.Empty<SalesReportRowDto>();
    public IReadOnlyList<TopProductDto> TopSellingProducts { get; set; } = Array.Empty<TopProductDto>();
    public IReadOnlyList<CustomerActivityDto> RecentCustomers { get; set; } = Array.Empty<CustomerActivityDto>();
    
    // Period comparison
    public decimal LastMonthSales { get; set; }
    public decimal ThisMonthSales { get; set; }
    public decimal MonthlySalesGrowth => LastMonthSales > 0 ? ((ThisMonthSales - LastMonthSales) / LastMonthSales) * 100 : 0;
}

public record TopProductDto(int ProductId, string ProductName, int QuantitySold, decimal Revenue);
public record CustomerActivityDto(int CustomerId, string CustomerName, DateTime LastPurchase, decimal TotalSpent);
