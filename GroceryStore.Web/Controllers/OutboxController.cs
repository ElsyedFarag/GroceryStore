using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize]
public class OutboxController : Controller
{
    private readonly IOutboxService _outboxService;

    public OutboxController(IOutboxService outboxService)
    {
        _outboxService = outboxService;
    }

    /// <summary>Puts an abandoned WhatsApp send back into the queue for an immediate retry
    /// (on the next OutboxDispatcherJob tick, within about a minute), instead of waiting for the
    /// cashier/owner to resend it manually from the invoice page.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryNow(int id, string? returnUrl, CancellationToken ct)
    {
        await _outboxService.RequeueNowAsync(id, ct);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }
}
