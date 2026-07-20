using AutoMapper;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class NotificationService : INotificationService
{
    // Below this, a customer/supplier balance is considered noteworthy enough to flag.
    // A real deployment might make this configurable per store; kept as a constant for simplicity.
    private const decimal DebtThreshold = 0m;

    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IEmailService _emailService;

    public NotificationService(IUnitOfWork uow, IMapper mapper, IEmailService emailService)
    {
        _uow = uow;
        _mapper = mapper;
        _emailService = emailService;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(CancellationToken ct = default)
    {
        var notifications = await _uow.Notifications.Query()
            .Where(n => !n.IsRead)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(notifications);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetAllAsync(CancellationToken ct = default)
    {
        var notifications = await _uow.Notifications.Query()
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(notifications);
    }

    public async Task MarkAsReadAsync(int id, CancellationToken ct = default)
    {
        var notification = await _uow.Notifications.GetByIdAsync(id, ct);
        if (notification is null) return;

        notification.IsRead = true;
        _uow.Notifications.Update(notification);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(CancellationToken ct = default)
    {
        var unread = await _uow.Notifications.Query()
            .Where(n => !n.IsRead)
            .ToListAsync(ct);

        if (unread.Count == 0) return;

        foreach (var notification in unread)
        {
            notification.IsRead = true;
            _uow.Notifications.Update(notification);
        }

        await _uow.SaveChangesAsync(ct);
    }

    public async Task GenerateNotificationsAsync(CancellationToken ct = default)
    {
        var existingUnread = await _uow.Notifications.Query()
            .Where(n => !n.IsRead)
            .Select(n => new { n.Type, n.ReferenceId })
            .ToListAsync(ct);

        bool AlreadyFlagged(NotificationType type, int? refId) =>
            existingUnread.Any(n => n.Type == type && n.ReferenceId == refId);

        var newNotifications = new List<Notification>();
        var newLowStockProducts = new List<Product>();

        // Low stock products.
        var lowStockProducts = await _uow.Products.Query()
            .Include(p => p.PreferredSupplier)
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .ToListAsync(ct);

        foreach (var product in lowStockProducts.Where(p => !AlreadyFlagged(NotificationType.LowStock, p.Id)))
        {
            var reorderHint = product.PreferredSupplier is not null
                ? $" أعد الطلب من المورد: {product.PreferredSupplier.Name}."
                : string.Empty;

            newNotifications.Add(new Notification
            {
                Type = NotificationType.LowStock,
                Message = $"'{product.Name}' على وشك النفاد ({product.CurrentStock} متبقي، الحد الأدنى {product.MinimumStock}).{reorderHint}",
                ReferenceType = nameof(Product),
                ReferenceId = product.Id
            });
            newLowStockProducts.Add(product);
        }

        // Outstanding customer debts.
        var indebtedCustomers = await _uow.Customers.Query()
            .Where(c => c.CurrentBalance > DebtThreshold)
            .ToListAsync(ct);

        foreach (var customer in indebtedCustomers.Where(c => !AlreadyFlagged(NotificationType.CustomerDebt, c.Id)))
        {
            newNotifications.Add(new Notification
            {
                Type = NotificationType.CustomerDebt,
                Message = $"العميل '{customer.Name}' عليه رصيد مستحق {customer.CurrentBalance:C}.",
                ReferenceType = nameof(Customer),
                ReferenceId = customer.Id
            });
        }

        // Outstanding supplier balances.
        var owedSuppliers = await _uow.Suppliers.Query()
            .Where(s => s.CurrentBalance > DebtThreshold)
            .ToListAsync(ct);

        foreach (var supplier in owedSuppliers.Where(s => !AlreadyFlagged(NotificationType.SupplierBalance, s.Id)))
        {
            newNotifications.Add(new Notification
            {
                Type = NotificationType.SupplierBalance,
                Message = $"عليك رصيد مستحق للمورد '{supplier.Name}' بقيمة {supplier.CurrentBalance:C}.",
                ReferenceType = nameof(Supplier),
                ReferenceId = supplier.Id
            });
        }

        // Products that have expired or are within the near-expiry window.
        var expiryCutoff = DateTime.Today.AddDays(Product.NearExpiryWindowDays);
        var expiringProducts = await _uow.Products.Query()
            .Where(p => p.IsActive && p.ExpiryDate != null && p.ExpiryDate.Value.Date <= expiryCutoff)
            .ToListAsync(ct);

        foreach (var product in expiringProducts.Where(p => !AlreadyFlagged(NotificationType.NearExpiry, p.Id)))
        {
            var message = product.IsExpired
                ? $"'{product.Name}' expired on {product.ExpiryDate:yyyy-MM-dd}."
                : $"'{product.Name}' expires soon ({product.ExpiryDate:yyyy-MM-dd}).";

            newNotifications.Add(new Notification
            {
                Type = NotificationType.NearExpiry,
                Message = message,
                ReferenceType = nameof(Product),
                ReferenceId = product.Id
            });
        }

        if (newNotifications.Count == 0) return;

        foreach (var n in newNotifications)
            await _uow.Notifications.AddAsync(n, ct);

        await _uow.SaveChangesAsync(ct);

        if (newLowStockProducts.Count > 0 && _emailService.IsEnabled)
            await SendLowStockDigestEmailAsync(newLowStockProducts, ct);
    }

    private async Task SendLowStockDigestEmailAsync(IReadOnlyList<Product> products, CancellationToken ct)
    {
        var subject = products.Count == 1
            ? $"تنبيه نفاد مخزون: {products[0].Name}"
            : $"تنبيه نفاد مخزون: {products.Count} منتجات";

        var rows = string.Join(string.Empty, products.Select(p =>
            $"<tr><td style=\"padding:4px 10px;\">{p.Name}</td>" +
            $"<td style=\"padding:4px 10px;\">{p.CurrentStock}</td>" +
            $"<td style=\"padding:4px 10px;\">{p.MinimumStock}</td>" +
            $"<td style=\"padding:4px 10px;\">{p.PreferredSupplier?.Name ?? "-"}</td></tr>"));

        var body =
            "<p>المنتجات التالية وصلت إلى الحد الأدنى للمخزون أو أقل منه:</p>" +
            "<table style=\"border-collapse:collapse;\" border=\"1\" cellspacing=\"0\">" +
            "<tr><th style=\"padding:4px 10px;\">المنتج</th><th style=\"padding:4px 10px;\">المتوفر</th><th style=\"padding:4px 10px;\">الحد الأدنى</th><th style=\"padding:4px 10px;\">المورد المقترح</th></tr>" +
            rows +
            "</table>";

        try
        {
            await _emailService.SendToAdminsAsync(subject, body, ct);
        }
        catch
        {
            // Never let an email delivery failure block notification generation; the in-app
            // notification was already saved, so nothing is lost — just the extra email nudge.
        }
    }
}