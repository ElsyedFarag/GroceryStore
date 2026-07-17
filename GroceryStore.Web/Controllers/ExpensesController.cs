using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.InventoryManagement)]
public class ExpensesController : Controller
{
    private readonly IExpenseService _expenseService;

    public ExpensesController(IExpenseService expenseService)
    {
        _expenseService = expenseService;
    }

    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var result = await _expenseService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20 }, ct);
        return View(result);
    }

    public IActionResult Create() => View(new CreateExpenseDto());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateExpenseDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(dto);

        var result = await _expenseService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        TempData["Success"] = "تم تسجيل المصروف بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _expenseService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم حذف المصروف." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }
}
