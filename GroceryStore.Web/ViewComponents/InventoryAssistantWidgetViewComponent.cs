using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.ViewComponents;

/// <summary>
/// Small panel embedded on the Inventory index page: shows the top reorder suggestion(s) and
/// anomaly count at a glance, with a link through to the full AI Inventory Assistant dashboard.
/// </summary>
public class InventoryAssistantWidgetViewComponent : ViewComponent
{
    private readonly IInventoryAssistantService _assistantService;

    public InventoryAssistantWidgetViewComponent(IInventoryAssistantService assistantService)
    {
        _assistantService = assistantService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var dashboard = await _assistantService.GetDashboardAsync();
        return View(dashboard);
    }
}
