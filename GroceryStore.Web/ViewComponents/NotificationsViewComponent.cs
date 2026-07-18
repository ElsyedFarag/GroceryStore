using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.ViewComponents;

/// <summary>
/// Renders the notification bell in the header (unread count badge + dropdown list).
/// Backed by INotificationService, which is already scanned/populated by
/// GroceryStore.Infrastructure's NotificationGenerationJob every 30 minutes.
/// </summary>
public class NotificationsViewComponent : ViewComponent
{
    private readonly INotificationService _notificationService;

    public NotificationsViewComponent(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var unread = await _notificationService.GetUnreadAsync();
        return View(unread);
    }
}
