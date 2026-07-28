using Microsoft.AspNetCore.SignalR;

namespace GroceryStore.Web.Hubs;

/// <summary>
/// Relays live cart/checkout state from a cashier's POS screen to a second, customer-facing
/// display screen (e.g. a monitor on a swivel mount facing the customer). No business logic or
/// persistence here — it's a pure pass-through so the customer display updates in real time as
/// the cashier scans items, with no polling.
///
/// Channels are keyed by the cashier's user Id: the POS page (which knows who's logged in) pushes
/// updates by calling <see cref="PushUpdate"/> with its own cashierId, and the customer display
/// page (opened from a link the POS page generates, so it already carries the right cashierId)
/// joins that same channel by calling <see cref="JoinChannel"/>. This keeps multiple simultaneous
/// POS terminals in a multi-register store from crosstalking with each other's displays.
/// </summary>
public class CustomerDisplayHub : Hub
{
    public async Task JoinChannel(string cashierId)
    {
        if (!string.IsNullOrWhiteSpace(cashierId))
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(cashierId));
    }

    /// <summary>Called by the POS page on every cart change. <paramref name="payload"/> is passed through
    /// untouched (a JSON-serializable object built client-side) — the hub doesn't need to understand its shape.</summary>
    public async Task PushUpdate(string cashierId, object payload)
    {
        if (string.IsNullOrWhiteSpace(cashierId))
            return;

        await Clients.Group(GroupName(cashierId)).SendAsync("CartUpdated", payload);
    }

    private static string GroupName(string cashierId) => $"customer-display:{cashierId}";
}
