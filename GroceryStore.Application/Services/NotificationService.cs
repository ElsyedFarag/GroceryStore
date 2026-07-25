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
    private readonly IWhatsAppService _whatsAppService;
    private readonly IAppSettingsService _settingsService;

    public NotificationService(
        IUnitOfWork uow,
        IMapper mapper,
        IEmailService emailService,
        IWhatsAppService whatsAppService,
        IAppSettingsService settingsService)
    {
        _uow = uow;
        _mapper = mapper;
        _emailService = emailService;
        _whatsAppService = whatsAppService;
        _settingsService = settingsService;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(CancellationToken ct = default)
    {
        var notifications = await _uow.Notifications.Query()
            .Where(n => !n.IsRead && n.Type != NotificationType.OwnerAnnouncement)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(notifications);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetAllAsync(CancellationToken ct = default)
    {
        var notifications = await _uow.Notifications.Query()
            .Where(n => n.Type != NotificationType.OwnerAnnouncement)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(notifications);
    }

    /// <summary>
    /// Owner-to-client messages only (see class-level remarks on the interface). Kept out of
    /// GetAllAsync/GetUnreadAsync above so the "الرسائل" page and its bell are the only place
    /// these show up, separate from the regular system notifications.
    /// </summary>
    public async Task<IReadOnlyList<NotificationDto>> GetMessagesAsync(CancellationToken ct = default)
    {
        var messages = await _uow.Notifications.Query()
            .Where(n => n.Type == NotificationType.OwnerAnnouncement)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(messages);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUnreadMessagesAsync(CancellationToken ct = default)
    {
        var messages = await _uow.Notifications.Query()
            .Where(n => !n.IsRead && n.Type == NotificationType.OwnerAnnouncement)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<NotificationDto>>(messages);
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
            .Where(n => !n.IsRead && n.Type != NotificationType.OwnerAnnouncement)
            .ToListAsync(ct);

        if (unread.Count == 0) return;

        foreach (var notification in unread)
        {
            notification.IsRead = true;
            _uow.Notifications.Update(notification);
        }

        await _uow.SaveChangesAsync(ct);
    }

    public async Task MarkAllMessagesAsReadAsync(CancellationToken ct = default)
    {
        var unread = await _uow.Notifications.Query()
            .Where(n => !n.IsRead && n.Type == NotificationType.OwnerAnnouncement)
            .ToListAsync(ct);

        if (unread.Count == 0) return;

        foreach (var message in unread)
        {
            message.IsRead = true;
            _uow.Notifications.Update(message);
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
        var newNearExpiryProducts = new List<Product>();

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

        var newlyIndebtedCustomers = new List<Customer>();

        foreach (var customer in indebtedCustomers.Where(c => !AlreadyFlagged(NotificationType.CustomerDebt, c.Id)))
        {
            newNotifications.Add(new Notification
            {
                Type = NotificationType.CustomerDebt,
                Message = $"العميل '{customer.Name}' عليه رصيد مستحق {customer.CurrentBalance:C}.",
                ReferenceType = nameof(Customer),
                ReferenceId = customer.Id
            });
            newlyIndebtedCustomers.Add(customer);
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
               ? $"انتهت صلاحية المنتج '{product.Name}' بتاريخ {product.ExpiryDate:yyyy-MM-dd}."
               : $"ستنتهي صلاحية المنتج '{product.Name}' قريبًا بتاريخ {product.ExpiryDate:yyyy-MM-dd}.";

            newNotifications.Add(new Notification
            {
                Type = NotificationType.NearExpiry,
                Message = message,
                ReferenceType = nameof(Product),
                ReferenceId = product.Id
            });
            newNearExpiryProducts.Add(product);
        }

        if (newNotifications.Count == 0) return;

        foreach (var n in newNotifications)
            await _uow.Notifications.AddAsync(n, ct);

        await _uow.SaveChangesAsync(ct);

        if (newLowStockProducts.Count > 0 && _emailService.IsEnabled)
            await SendLowStockDigestEmailAsync(newLowStockProducts, ct);

        if (newNearExpiryProducts.Count > 0 && _emailService.IsEnabled)
            await SendNearExpiryDigestEmailAsync(newNearExpiryProducts, ct);

        if (newlyIndebtedCustomers.Count > 0 && _whatsAppService.IsEnabled)
            await SendCustomerDebtRemindersAsync(newlyIndebtedCustomers, ct);

        if (newLowStockProducts.Count > 0 && _whatsAppService.IsEnabled)
            await SendOwnerWhatsAppAlertAsync(BuildLowStockWhatsAppMessage(newLowStockProducts), ct);

        if (newNearExpiryProducts.Count > 0 && _whatsAppService.IsEnabled)
            await SendOwnerWhatsAppAlertAsync(BuildNearExpiryWhatsAppMessage(newNearExpiryProducts), ct);
    }

    /// <summary>
    /// Sends a short WhatsApp message to the store owner's own number (Settings > WhatsApp >
    /// "رقم واتساب المالك للتنبيهات") - separate from SendCustomerDebtRemindersAsync, which
    /// messages customers themselves. Does nothing if that number hasn't been configured.
    /// </summary>
    private async Task SendOwnerWhatsAppAlertAsync(string message, CancellationToken ct)
    {
        var store = await _settingsService.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(store.WhatsAppOwnerNotificationNumber)) return;

        try
        {
            await _whatsAppService.SendTextAsync(store.WhatsAppOwnerNotificationNumber, message, ct);
        }
        catch
        {
            // Never let a delivery failure block the rest of the scan; the in-app notification
            // (and the email digest, if enabled) were already saved, so nothing is lost entirely.
        }
    }

    private static string BuildLowStockWhatsAppMessage(IReadOnlyList<Product> products)
    {
        var lines = products.Take(20).Select(p => $"- {p.Name}: متبقي {p.CurrentStock} (الحد الأدنى {p.MinimumStock})");
        var header = products.Count == 1
            ? "⚠️ تنبيه نفاد مخزون:"
            : $"⚠️ تنبيه نفاد مخزون: {products.Count} منتج وصلوا للحد الأدنى أو أقل:";
        var suffix = products.Count > 20 ? $"\n...و{products.Count - 20} منتج آخر." : "";
        return header + "\n" + string.Join("\n", lines) + suffix;
    }

    private static string BuildNearExpiryWhatsAppMessage(IReadOnlyList<Product> products)
    {
        var lines = products.Take(20).Select(p => p.IsExpired
            ? $"- {p.Name}: انتهت الصلاحية بتاريخ {p.ExpiryDate:yyyy-MM-dd}"
            : $"- {p.Name}: تنتهي الصلاحية بتاريخ {p.ExpiryDate:yyyy-MM-dd}");
        var header = products.Count == 1
            ? "⏰ تنبيه انتهاء صلاحية:"
            : $"⏰ تنبيه انتهاء صلاحية: {products.Count} منتج قربوا على الانتهاء أو انتهوا بالفعل:";
        var suffix = products.Count > 20 ? $"\n...و{products.Count - 20} منتج آخر." : "";
        return header + "\n" + string.Join("\n", lines) + suffix;
    }

    /// <summary>
    /// Notifies each newly-flagged indebted customer directly on their own WhatsApp number
    /// (separate from the in-app admin notification created above). Customers without a
    /// registered phone number, or any single failed send, are skipped silently so one bad
    /// number never blocks the rest of the batch or the notification scan itself.
    /// </summary>
    private async Task SendCustomerDebtRemindersAsync(IReadOnlyList<Customer> customers, CancellationToken ct)
    {
        var store = await _settingsService.GetAsync(ct);

        foreach (var customer in customers)
        {
            if (string.IsNullOrWhiteSpace(customer.Phone)) continue;

            var message =
                $"مرحباً {customer.Name}\n" +
                $"تذكير من {store.StoreName}: يوجد رصيد مستحق على حسابكم بقيمة {customer.CurrentBalance:N2}.\n" +
                "نرجو سداد المبلغ في أقرب وقت ممكن. شاكرين تعاونكم.";

            try
            {
                await _whatsAppService.SendTextAsync(customer.Phone!, message, ct);
            }
            catch
            {
                // Never let a delivery failure block the rest of the scan; the in-app
                // notification was already saved, so the alert isn't lost entirely.
            }
        }
    }

    /// <summary>
    /// Turns owner announcements fetched from the license server into in-app Notification rows.
    /// Unlike GenerateNotificationsAsync's dedup (which only looks at unread ones, so a
    /// re-triggering condition can notify again after being read), an announcement must never
    /// reappear once seen — so this checks against ALL notifications of this type, read or not.
    /// </summary>
    public async Task ImportOwnerAnnouncementsAsync(IReadOnlyList<OwnerAnnouncementDto> announcements, CancellationToken ct = default)
    {
        if (announcements.Count == 0) return;

        var alreadyImportedIds = await _uow.Notifications.Query()
            .Where(n => n.Type == NotificationType.OwnerAnnouncement)
            .Select(n => n.ReferenceId)
            .ToListAsync(ct);

        var newOnes = announcements.Where(a => !alreadyImportedIds.Contains(a.Id)).ToList();
        if (newOnes.Count == 0) return;

        foreach (var announcement in newOnes)
        {
            await _uow.Notifications.AddAsync(new Notification
            {
                Type = NotificationType.OwnerAnnouncement,
                Message = announcement.Message,
                ReferenceType = nameof(OwnerAnnouncementDto),
                ReferenceId = announcement.Id,
                CreatedAt = announcement.CreatedAtUtc
            }, ct);
        }

        await _uow.SaveChangesAsync(ct);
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

    /// <summary>Mirrors SendLowStockDigestEmailAsync above, but for products that are expired or about to expire.</summary>
    private async Task SendNearExpiryDigestEmailAsync(IReadOnlyList<Product> products, CancellationToken ct)
    {
        var subject = products.Count == 1
            ? $"تنبيه انتهاء صلاحية: {products[0].Name}"
            : $"تنبيه انتهاء صلاحية: {products.Count} منتجات";

        var rows = string.Join(string.Empty, products.Select(p =>
            $"<tr><td style=\"padding:4px 10px;\">{p.Name}</td>" +
            $"<td style=\"padding:4px 10px;\">{p.ExpiryDate:yyyy-MM-dd}</td>" +
            $"<td style=\"padding:4px 10px;\">{(p.IsExpired ? "منتهية بالفعل" : "قريبة الانتهاء")}</td>" +
            $"<td style=\"padding:4px 10px;\">{p.CurrentStock}</td></tr>"));

        var body =
            "<p>المنتجات التالية انتهت صلاحيتها أو على وشك الانتهاء:</p>" +
            "<table style=\"border-collapse:collapse;\" border=\"1\" cellspacing=\"0\">" +
            "<tr><th style=\"padding:4px 10px;\">المنتج</th><th style=\"padding:4px 10px;\">تاريخ الانتهاء</th><th style=\"padding:4px 10px;\">الحالة</th><th style=\"padding:4px 10px;\">الكمية المتوفرة</th></tr>" +
            rows +
            "</table>";

        try
        {
            await _emailService.SendToAdminsAsync(subject, body, ct);
        }
        catch
        {
            // Same reasoning as SendLowStockDigestEmailAsync: never block the scan over an email failure.
        }
    }
}