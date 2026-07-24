using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize]
public class CustomersController : Controller
{
    private readonly ICustomerService _customerService;
    private readonly ICustomerStatementSender _statementSender;
    private readonly ILoyaltyService _loyaltyService;

    public CustomersController(ICustomerService customerService, ICustomerStatementSender statementSender, ILoyaltyService loyaltyService)
    {
        _customerService = customerService;
        _statementSender = statementSender;
        _loyaltyService = loyaltyService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default)
    {
        var result = await _customerService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = search }, ct);
        ViewBag.Search = search;
        return View(result);
    }

    public IActionResult Create() => View(new CreateCustomerDto());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateCustomerDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(dto);

        var result = await _customerService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        TempData["Success"] = "تم إضافة العميل بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var customer = await _customerService.GetByIdAsync(id, ct);
        if (customer is null) return NotFound();

        return View(new UpdateCustomerDto { Id = customer.Id, Name = customer.Name, Phone = customer.Phone, Address = customer.Address });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateCustomerDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(dto);

        var result = await _customerService.UpdateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        TempData["Success"] = "تم تحديث بيانات العميل.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _customerService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم حذف العميل." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Statement(int id, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = from.HasValue && to.HasValue ? new ReportDateRangeDto(from.Value, to.Value) : null;
        var statement = await _customerService.GetStatementAsync(id, range, ct);

        ViewBag.LoyaltyAccount = await _loyaltyService.GetAccountAsync(id, ct);
        ViewBag.LoyaltyTransactions = await _loyaltyService.GetTransactionHistoryAsync(
            id, new PagedRequest { PageNumber = 1, PageSize = 10 }, ct);

        return View(statement);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollLoyalty(int customerId, CancellationToken ct)
    {
        var result = await _loyaltyService.EnrollAsync(customerId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تسجيل العميل في برنامج الولاء."
            : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Statement), new { id = customerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendStatement(int id, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = from.HasValue && to.HasValue ? new ReportDateRangeDto(from.Value, to.Value) : null;
        var result = await _statementSender.SendStatementAsync(id, range, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إرسال كشف الحساب للعميل عبر واتساب."
            : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Statement), new { id, from, to });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(RecordCustomerPaymentDto dto, CancellationToken ct)
    {
        if (dto.Amount <= 0)
        {
            TempData["Error"] = "قيمة الدفعة يجب أن تكون أكبر من صفر.";
            return RedirectToAction(nameof(Statement), new { id = dto.CustomerId });
        }

        var result = await _customerService.RecordPaymentAsync(dto, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم تسجيل الدفعة بنجاح." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Statement), new { id = dto.CustomerId });
    }
}
