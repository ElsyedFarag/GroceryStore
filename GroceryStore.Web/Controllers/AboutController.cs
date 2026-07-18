using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

// Any logged-in user can see this — it's just contact/about info, not a management screen,
// so it isn't gated behind a specific Permissions.* policy like the other admin pages.
[Authorize]
public class AboutController : Controller
{
    public IActionResult Index() => View();
}
