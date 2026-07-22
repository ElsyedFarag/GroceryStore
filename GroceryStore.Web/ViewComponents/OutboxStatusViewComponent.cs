using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.ViewComponents;

/// <summary>
/// Renders the "outbox" icon in the header (badge + dropdown) showing WhatsApp invoice sends
/// that are still retrying or have been abandoned after repeated failures — see IOutboxService /
/// OutboxDispatcherJob. Kept separate from the notification bell since this is about a specific,
/// actionable delivery failure rather than a general store alert.
/// </summary>
public class OutboxStatusViewComponent : ViewComponent
{
    private readonly IOutboxService _outboxService;

    public OutboxStatusViewComponent(IOutboxService outboxService)
    {
        _outboxService = outboxService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var items = await _outboxService.GetActiveSummaryAsync(15);
        return View(items);
    }
}
