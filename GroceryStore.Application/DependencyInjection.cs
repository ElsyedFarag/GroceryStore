using System.Reflection;
using FluentValidation;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Mappings;
using GroceryStore.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(cfg => cfg.AddProfile<MappingProfile>());
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IUnitService, UnitService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IProductUnitService, ProductUnitService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IPurchaseInvoiceService, PurchaseInvoiceService>();
        services.AddScoped<IPurchaseReturnService, PurchaseReturnService>();
        services.AddScoped<ISalesInvoiceService, SalesInvoiceService>();
        services.AddScoped<ISalesReturnService, SalesReturnService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IInventoryAssistantService, InventoryAssistantService>();
        services.AddScoped<ICashBoxService, CashBoxService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISmartAnalyticsService, SmartAnalyticsService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<ILoyaltyService, LoyaltyService>();
        services.AddScoped<IProductDiscountService, ProductDiscountService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IInvoiceWhatsAppSender, InvoiceWhatsAppSender>();
        services.AddScoped<ICustomerStatementSender, CustomerStatementSender>();
        services.AddScoped<IOutboxService, OutboxService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();

        return services;
    }
}
