using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.ProductsManagement)]
public class ProductDiscountsController : Controller
{
    private readonly IProductDiscountService _discountService;
    private readonly IProductService _productService;

    public ProductDiscountsController(IProductDiscountService discountService, IProductService productService)
    {
        _discountService = discountService;
        _productService = productService;
    }

    /// <summary>Lists all scheduled discounts, optionally filtered to one product (linked from the product's Edit page).</summary>
    public async Task<IActionResult> Index(int? productId, CancellationToken ct)
    {
        var discounts = productId.HasValue
            ? await _discountService.GetForProductAsync(productId.Value, ct)
            : await _discountService.GetAllAsync(ct);

        ViewBag.ProductId = productId;
        ViewBag.ProductName = productId.HasValue ? (await _productService.GetByIdAsync(productId.Value, ct))?.Name : null;

        return View(discounts);
    }

    public async Task<IActionResult> Create(int? productId, CancellationToken ct)
    {
        await PopulateProductsAsync(ct);
        return View(new CreateProductDiscountDto
        {
            ProductId = productId ?? 0,
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(7)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateProductDiscountDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        var result = await _discountService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم إضافة العرض بنجاح.";
        return RedirectToAction(nameof(Index), new { productId = dto.ProductId });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var discount = await _discountService.GetByIdAsync(id, ct);
        if (discount is null) return NotFound();

        await PopulateProductsAsync(ct);
        return View(new UpdateProductDiscountDto
        {
            Id = discount.Id,
            ProductId = discount.ProductId,
            Type = discount.Type,
            Value = discount.Value,
            StartDate = discount.StartDate,
            EndDate = discount.EndDate,
            IsActive = discount.IsActive,
            Notes = discount.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateProductDiscountDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        var result = await _discountService.UpdateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم تحديث العرض بنجاح.";
        return RedirectToAction(nameof(Index), new { productId = dto.ProductId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? productId, CancellationToken ct)
    {
        var result = await _discountService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف العرض بنجاح."
            : string.Join(" ", result.Errors);

        return RedirectToAction(nameof(Index), new { productId });
    }

    private async Task PopulateProductsAsync(CancellationToken ct)
    {
        var products = await _productService.SearchAsync(new GroceryStore.Application.Common.PagedRequest { PageSize = 200 }, ct: ct);
        ViewBag.Products = products.Items.Select(p => new SelectListItem(p.Name, p.Id.ToString()));
    }
}
