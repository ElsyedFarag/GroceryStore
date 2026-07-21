using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// Dedicated "الرسائل" page for messages the app owner sends to this install through the
/// License Server admin panel (see IOwnerAnnouncementFetcher / OwnerAnnouncementPollingJob).
/// Deliberately separate from NotificationsController: those are the store's own system
/// alerts (low stock, debts, expiry); these are messages from the software owner/support.
/// </summary>
[Authorize]
public class MessagesController : Controller
{
    private readonly INotificationService _notificationService;

    public MessagesController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var messages = await _notificationService.GetMessagesAsync(ct);
        return View(messages);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id, string? returnUrl, CancellationToken ct)
    {
        await _notificationService.MarkAsReadAsync(id, ct);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(string? returnUrl, CancellationToken ct)
    {
        await _notificationService.MarkAllMessagesAsReadAsync(ct);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }
}
