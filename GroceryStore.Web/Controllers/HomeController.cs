using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly IReportService _reportService;
    private readonly ICashBoxService _cashBoxService;
    private readonly INotificationService _notificationService;
    private readonly ICustomerService _customerService;
    private readonly IProductService _productService;
    private readonly IUnitOfWork _uow;

    public HomeController(
        IReportService reportService,
        ICashBoxService cashBoxService,
        INotificationService notificationService,
        ICustomerService customerService,
        IProductService productService,
        IUnitOfWork uow)
    {
        _reportService = reportService;
        _cashBoxService = cashBoxService;
        _notificationService = notificationService;
        _customerService = customerService;
        _productService = productService;
        _uow = uow;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var today = DateTime.UtcNow.Date;

        var last7Days = new ReportDateRangeDto(
            today.AddDays(-6),
            today.AddDays(1).AddTicks(-1));

        var thisMonth = new ReportDateRangeDto(
            new DateTime(today.Year, today.Month, 1),
            today.AddDays(1).AddTicks(-1));

        var lastMonth = new ReportDateRangeDto(
            new DateTime(today.Year, today.Month, 1).AddMonths(-1),
            new DateTime(today.Year, today.Month, 1).AddTicks(-1));


        // Daily sales
        var dailySales = await _reportService.GetDailySalesAsync(last7Days, ct);

        var todayRow = dailySales
            .FirstOrDefault(d => d.Date == today);


        // Monthly comparison
        var thisMonthReport = await _reportService.GetDailySalesAsync(thisMonth, ct);
        var lastMonthReport = await _reportService.GetDailySalesAsync(lastMonth, ct);

        var thisMonthTotal = thisMonthReport.Sum(r => r.TotalSales);
        var lastMonthTotal = lastMonthReport.Sum(r => r.TotalSales);



        // Today's refunds
        var todayRefunds = await _uow.SalesReturns.Query()
            .Where(r => r.CreatedAt.Date == today)
            .SumAsync(r => r.TotalAmount, ct);



        // Inventory statistics
        var inventoryStats = await _uow.Products.Query()
            .GroupBy(p => 1)
            .Select(g => new
            {
                TotalProducts = g.Count(),
                ActiveProducts = g.Count(p => p.IsActive),
                LowStockCount = g.Count(
                    p => p.IsActive &&
                         p.CurrentStock <= p.MinimumStock),

                InventoryValue = g.Sum(
                    p => p.CurrentStock * p.SellingPrice)
            })
            .FirstOrDefaultAsync(ct);



        // Customer debt
        var totalCustomerDebt = await _uow.Customers.Query()
            .Where(c => c.CurrentBalance > 0)
            .SumAsync(c => c.CurrentBalance, ct);



        // Supplier balance
        var totalSupplierBalance = await _uow.Suppliers.Query()
            .Where(s => s.CurrentBalance > 0)
            .SumAsync(s => s.CurrentBalance, ct);



        // Top selling products last 7 days
        var topProductsData = await _uow.SalesInvoiceItems.Query()
            .Where(i => i.SalesInvoice.CreatedAt >= today.AddDays(-6))
            .Where(i => !i.SalesInvoice.IsDeleted)
            .Where(i => !i.Product.IsDeleted)
            .GroupBy(i => new
            {
                i.ProductId,
                Name = i.Product.Name
            })
            .Select(g => new
            {
                ProductId = g.Key.ProductId,
                Name = g.Key.Name,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.Price)
            })
            .OrderByDescending(x => x.Revenue)
            .Take(5)
            .ToListAsync(ct);


        var topProducts = topProductsData
            .Select(x => new TopProductDto(
                x.ProductId,
                x.Name,
                (int)x.Quantity,
                x.Revenue))
            .ToList();



        // Recent customers
        var recentCustomersData = await _uow.SalesInvoices.Query()
            .Where(s => s.CustomerId.HasValue)
            .GroupBy(s => new
            {
                CustomerId = s.CustomerId,
                Name = s.Customer!.Name
            })
            .Select(g => new
            {
                CustomerId = g.Key.CustomerId!.Value,
                Name = g.Key.Name,
                LastPurchase = g.Max(s => s.CreatedAt),
                TotalAmount = g.Sum(s => s.TotalAmount)
            })
            .OrderByDescending(x => x.LastPurchase)
            .Take(5)
            .ToListAsync(ct);


        var recentCustomers = recentCustomersData
            .Select(x => new CustomerActivityDto(
                x.CustomerId,
                x.Name,
                x.LastPurchase,
                x.TotalAmount))
            .ToList();



        // Cash box
        var cashBox = await _cashBoxService.GetMainCashBoxAsync(ct);



        // Low stock products
        var lowStock = await _reportService.GetLowStockReportAsync(ct);



        // Notifications
        var notifications = await _notificationService.GetUnreadAsync(ct);



        var model = new DashboardViewModel
        {
            TodaySales = todayRow?.TotalSales ?? 0,

            TodayInvoiceCount = todayRow?.InvoiceCount ?? 0,

            TodayRefunds = todayRefunds,

            CashBoxBalance = cashBox?.CurrentBalance ?? 0,


            TotalCustomerDebt = totalCustomerDebt,

            TotalSupplierBalance = totalSupplierBalance,


            TotalProducts = inventoryStats?.TotalProducts ?? 0,

            ActiveProducts = inventoryStats?.ActiveProducts ?? 0,

            LowStockCount = inventoryStats?.LowStockCount ?? 0,

            TotalInventoryValue = inventoryStats?.InventoryValue ?? 0,


            LowStockProducts = lowStock,

            Notifications = notifications,


            Last7DaysSales = dailySales,

            TopSellingProducts = topProducts,

            RecentCustomers = recentCustomers,


            ThisMonthSales = thisMonthTotal,

            LastMonthSales = lastMonthTotal
        };


        return View(model);
    }
    public IActionResult Error() => View();
}
