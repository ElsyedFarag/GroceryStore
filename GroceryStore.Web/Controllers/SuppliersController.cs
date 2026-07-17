using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SuppliersManagement)]
public class SuppliersController : Controller
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default)
    {
        var result = await _supplierService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = search }, ct);
        ViewBag.Search = search;
        return View(result);
    }

    public IActionResult Create() => View(new CreateSupplierDto());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSupplierDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(dto);

        var result = await _supplierService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        TempData["Success"] = "تم إضافة المورد بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var supplier = await _supplierService.GetByIdAsync(id, ct);
        if (supplier is null) return NotFound();

        return View(new UpdateSupplierDto { Id = supplier.Id, Name = supplier.Name, Phone = supplier.Phone, Address = supplier.Address, Email = supplier.Email });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateSupplierDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(dto);

        var result = await _supplierService.UpdateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        TempData["Success"] = "تم تحديث بيانات المورد.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _supplierService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم حذف المورد." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Statement(int id, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = from.HasValue && to.HasValue ? new ReportDateRangeDto(from.Value, to.Value) : null;
        var statement = await _supplierService.GetStatementAsync(id, range, ct);
        return View(statement);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(RecordSupplierPaymentDto dto, CancellationToken ct)
    {
        var result = await _supplierService.RecordPaymentAsync(dto, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم تسجيل الدفعة بنجاح." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Statement), new { id = dto.SupplierId });
    }
}
