using GroceryStore.Application.Common;
using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// Prints self-adhesive barcode labels for products directly from the app — most useful for
/// items received without a manufacturer barcode, where the store has already generated an
/// internal EAN-13 code (see IProductService.GenerateBarcodeAsync / BarcodeGenerator). Uses the
/// browser's own print dialog (via Ean13SvgRenderer) rather than ESC/POS, so it isn't tied to
/// the Windows-only thermal receipt printing path and works with any printer the OS can see.
/// </summary>
[Authorize(Policy = Permissions.ProductsManagement)]
public class BarcodeLabelsController : Controller
{
    private const int MaxLabelsPerProduct = 200;

    private readonly IProductService _productService;

    public BarcodeLabelsController(IProductService productService)
    {
        _productService = productService;
    }

    // GET /BarcodeLabels/Prepare?ids=1&ids=2 — lets the user set how many labels per product
    // before anything gets rendered.
    public async Task<IActionResult> Prepare(int[] ids, CancellationToken ct)
    {
        if (ids is null || ids.Length == 0)
        {
            TempData["Error"] = "من فضلك اختر منتجًا واحدًا على الأقل لطباعة الباركود.";
            return RedirectToAction("Index", "Products");
        }

        var items = new List<BarcodeLabelItemViewModel>();
        foreach (var id in ids.Distinct())
        {
            var product = await _productService.GetByIdAsync(id, ct);
            if (product is null) continue;

            items.Add(new BarcodeLabelItemViewModel
            {
                ProductId = product.Id,
                Name = product.Name,
                Barcode = product.Barcode,
                Price = product.SellingPrice,
                Quantity = 1
            });
        }

        if (items.Count == 0)
        {
            TempData["Error"] = "تعذر العثور على المنتجات المختارة.";
            return RedirectToAction("Index", "Products");
        }

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Print(List<BarcodeLabelItemViewModel>? items)
    {
        var toPrint = (items ?? new List<BarcodeLabelItemViewModel>())
            .Where(i => i.Quantity > 0 && !string.IsNullOrWhiteSpace(i.Barcode))
            .ToList();

        foreach (var item in toPrint)
            item.Quantity = Math.Min(item.Quantity, MaxLabelsPerProduct);

        if (toPrint.Count == 0)
        {
            TempData["Error"] = "من فضلك حدد عدد ملصقات واحد على الأقل.";
            return RedirectToAction("Index", "Products");
        }

        return View(toPrint);
    }
}
