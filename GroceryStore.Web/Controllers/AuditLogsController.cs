using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>Who changed what and when — restricted to Admins since it exposes every user's activity.</summary>
[Authorize(Policy = Permissions.UsersManagement)]
public class AuditLogsController : Controller
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    public async Task<IActionResult> Index(string? entityName, DateTime? fromDate, DateTime? toDate, int page = 1, CancellationToken ct = default)
    {
        var filter = new AuditLogFilterDto
        {
            EntityName = entityName,
            FromDate = fromDate,
            ToDate = toDate,
            PageNumber = page < 1 ? 1 : page,
            PageSize = 30
        };

        var result = await _auditLogService.SearchAsync(filter, ct);
        ViewBag.EntityNames = await _auditLogService.GetEntityNamesAsync(ct);
        ViewBag.Filter = filter;

        return View(result);
    }
}
