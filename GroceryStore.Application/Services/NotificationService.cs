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

    public NotificationService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(CancellationToken ct = default)
    {
        var notifications = await _uow.Notifications.Query()
            .Where(n => !n.IsRead)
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

    public async Task GenerateNotificationsAsync(CancellationToken ct = default)
    {
        var existingUnread = await _uow.Notifications.Query()
            .Where(n => !n.IsRead)
            .Select(n => new { n.Type, n.ReferenceId })
            .ToListAsync(ct);

        bool AlreadyFlagged(NotificationType type, int? refId) =>
            existingUnread.Any(n => n.Type == type && n.ReferenceId == refId);

        var newNotifications = new List<Notification>();

        // Low stock products.
        var lowStockProducts = await _uow.Products.Query()
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .ToListAsync(ct);

        foreach (var product in lowStockProducts.Where(p => !AlreadyFlagged(NotificationType.LowStock, p.Id)))
        {
            newNotifications.Add(new Notification
            {
                Type = NotificationType.LowStock,
                Message = $"'{product.Name}' is low on stock ({product.CurrentStock} remaining, minimum {product.MinimumStock}).",
                ReferenceType = nameof(Product),
                ReferenceId = product.Id
            });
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
                Message = $"Customer '{customer.Name}' owes {customer.CurrentBalance:C}.",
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
                Message = $"You owe supplier '{supplier.Name}' {supplier.CurrentBalance:C}.",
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
    }
}
