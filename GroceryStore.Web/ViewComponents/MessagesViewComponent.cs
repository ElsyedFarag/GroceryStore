using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.ViewComponents;

/// <summary>
/// Renders the "messages" envelope in the header (unread count badge + dropdown list) for
/// owner-to-client announcements. Deliberately separate from NotificationsViewComponent so
/// these messages have their own dedicated place instead of being mixed into the bell.
/// </summary>
public class MessagesViewComponent : ViewComponent
{
    private readonly INotificationService _notificationService;

    public MessagesViewComponent(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var unread = await _notificationService.GetUnreadMessagesAsync();
        return View(unread);
    }
}
