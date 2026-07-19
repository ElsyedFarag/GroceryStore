using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        // Assumes INotificationService exposes GetAllAsync(CancellationToken) returning
        // all notifications ordered by CreatedAt descending. Adjust the method name here
        // if your interface calls it something else (e.g. GetAllNotificationsAsync).
        var notifications = await _notificationService.GetAllAsync(ct);
        return View(notifications);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id, string? returnUrl, CancellationToken ct)
    {
        await _notificationService.MarkAsReadAsync(id, ct);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(string? returnUrl, CancellationToken ct)
    {
        // Assumes INotificationService exposes MarkAllAsReadAsync(CancellationToken).
        // Adjust the method name here if your interface calls it something else.
        await _notificationService.MarkAllAsReadAsync(ct);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }
}