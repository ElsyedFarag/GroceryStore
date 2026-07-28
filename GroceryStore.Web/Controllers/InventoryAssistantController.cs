using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// The AI Inventory Assistant dashboard: reorder suggestions, anomaly detection (always offline,
/// rule-based), and a chat Q&amp;A over the store's own data. The chat can optionally be answered by
/// an external AI/LLM provider configured in Settings — see IInventoryAssistantService.
/// </summary>
[Authorize(Policy = Permissions.InventoryManagement)]
public class InventoryAssistantController : Controller
{
    private readonly IInventoryAssistantService _assistantService;

    public InventoryAssistantController(IInventoryAssistantService assistantService)
    {
        _assistantService = assistantService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dashboard = await _assistantService.GetDashboardAsync(ct);
        var reorderSuggestions = await _assistantService.GetReorderSuggestionsAsync(ct);
        var anomalies = await _assistantService.GetAnomaliesAsync(ct);

        ViewBag.ReorderSuggestions = reorderSuggestions;
        ViewBag.Anomalies = anomalies;
        return View(dashboard);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask([FromBody] AskRequest request, CancellationToken ct)
    {
        var response = await _assistantService.AskAsync(request?.Message ?? string.Empty, ct);
        return Json(response);
    }

    public class AskRequest
    {
        public string? Message { get; set; }
    }
}
