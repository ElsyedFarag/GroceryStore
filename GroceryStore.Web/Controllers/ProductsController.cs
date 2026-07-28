using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.ProductsManagement)]
public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly IProductUnitService _productUnitService;
    private readonly ICategoryService _categoryService;
    private readonly IUnitService _unitService;
    private readonly ISupplierService _supplierService;
    private readonly IFileStorageService _fileStorage;
    private readonly IAuthorizationService _authorizationService;

    public ProductsController(IProductService productService, IProductUnitService productUnitService, ICategoryService categoryService, IUnitService unitService, ISupplierService supplierService, IFileStorageService fileStorage, IAuthorizationService authorizationService)
    {
        _productService = productService;
        _productUnitService = productUnitService;
        _categoryService = categoryService;
        _unitService = unitService;
        _supplierService = supplierService;
        _fileStorage = fileStorage;
        _authorizationService = authorizationService;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, bool nearExpiryOnly = false, int page = 1, CancellationToken ct = default)
    {
        var request = new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = search };
        var result = await _productService.SearchAsync(request, categoryId, nearExpiryOnly, ct);

        ViewBag.Categories = await GetCategorySelectListAsync(ct);
        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.NearExpiryOnly = nearExpiryOnly;

        return View(result);
    }
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var product = await _productService.GetByIdAsync(id, ct);
        if (product is null) return NotFound();

        return View(product);
    }
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PopulateDropdownsAsync(ct);
        return View(new CreateProductDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)] // ~10 MB: comfortably covers a 5 MB image plus the rest of the form fields
    public async Task<IActionResult> Create(CreateProductDto dto, IFormFile? imageFile, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        if (imageFile is { Length: > 0 })
        {
            try
            {
                await using var stream = imageFile.OpenReadStream();
                dto.ImagePath = await _fileStorage.SaveAsync(stream, imageFile.FileName, "products", ct);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateDropdownsAsync(ct);
                return View(dto);
            }
        }

        var result = await _productService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم إضافة المنتج بنجاح. أضف الآن وحدات إضافية (مثل الكرتونة) إذا احتجت.";
        return RedirectToAction(nameof(Edit), new { id = result.Data!.Id });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var product = await _productService.GetByIdAsync(id, ct);
        if (product is null) return NotFound();

        await PopulateDropdownsAsync(ct);
        return View(new UpdateProductDto
        {
            Id = product.Id,
            Name = product.Name,
            Barcode = product.Barcode,
            Description = product.Description,
            CategoryId = product.CategoryId,
            UnitId = product.UnitId,
            PurchasePrice = product.PurchasePrice,
            SellingPrice = product.SellingPrice,
            MinimumStock = product.MinimumStock,
            ExpiryDate = product.ExpiryDate,
            ImagePath = product.ImagePath,
            IsActive = product.IsActive,
            IsSoldByWeight = product.IsSoldByWeight,
            IsTaxable = product.IsTaxable,
            PreferredSupplierId = product.PreferredSupplierId
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> Edit(UpdateProductDto dto, IFormFile? imageFile, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        // Fine-grained permission check: ProductsManagement (class-level [Authorize]) lets a user
        // reach this form and change most fields, but changing the purchase/selling price needs the
        // separate EditProductPrice permission (Admin-only by default — see RolePermissions). Rather
        // than blocking the whole save, only the price change itself is rejected so e.g. a
        // StoreKeeper can still correct a barcode or expiry date without needing an Admin involved.
        var existing = await _productService.GetByIdAsync(dto.Id, ct);
        if (existing is null) return NotFound();

        var priceChanged = existing.PurchasePrice != dto.PurchasePrice || existing.SellingPrice != dto.SellingPrice;
        if (priceChanged)
        {
            var priceAuth = await _authorizationService.AuthorizeAsync(User, Permissions.EditProductPrice);
            if (!priceAuth.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "ليس لديك صلاحية تعديل سعر الشراء أو البيع لهذا المنتج. عدّل السعر لاحقًا عبر حساب لديه هذه الصلاحية، أو احفظ بقية التعديلات بدون تغيير السعر.");
                await PopulateDropdownsAsync(ct);
                return View(dto);
            }
        }

        if (imageFile is { Length: > 0 })
        {
            try
            {
                await using var stream = imageFile.OpenReadStream();
                dto.ImagePath = await _fileStorage.SaveAsync(stream, imageFile.FileName, "products", ct);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateDropdownsAsync(ct);
                return View(dto);
            }
        }

        var result = await _productService.UpdateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم تحديث المنتج بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _productService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم حذف المنتج." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    // Used by the POS screen (and could be exposed for a barcode scanner) to look products up live.
    [HttpGet]
    public async Task<IActionResult> LookupByBarcode(string barcode, CancellationToken ct)
    {
        var product = await _productService.GetByBarcodeAsync(barcode, ct);
        return product is null ? NotFound() : Json(product);
    }

    /// <summary>Generates a fresh, unused barcode (or 5-digit item code for weight-sold products) for the Create/Edit forms.</summary>
    [HttpGet]
    public async Task<IActionResult> GenerateBarcode(bool isSoldByWeight, CancellationToken ct)
    {
        var barcode = await _productService.GenerateBarcodeAsync(isSoldByWeight, ct);
        return Json(new { barcode });
    }

    // --- Extra units (e.g. "Carton" alongside a product's base "Piece") ---------------------
    // Called via fetch() from the product Edit page's "units" panel.

    [HttpGet]
    public async Task<IActionResult> GetProductUnits(int productId, CancellationToken ct)
        => Json(await _productUnitService.GetForProductAsync(productId, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProductUnit(CreateProductUnitDto dto, CancellationToken ct)
    {
        var result = await _productUnitService.CreateAsync(dto, ct);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });
        return Json(result.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProductUnit(UpdateProductUnitDto dto, CancellationToken ct)
    {
        var result = await _productUnitService.UpdateAsync(dto, ct);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });
        return Json(result.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProductUnit(int id, CancellationToken ct)
    {
        var result = await _productUnitService.DeleteAsync(id, ct);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });
        return Json(new { success = true });
    }

    private async Task PopulateDropdownsAsync(CancellationToken ct)
    {
        ViewBag.Categories = await GetCategorySelectListAsync(ct);
        ViewBag.Units = (await _unitService.GetAllAsync(ct))
            .Select(u => new SelectListItem($"{u.Name} ({u.Symbol})", u.Id.ToString()));
        var suppliers = await _supplierService.SearchAsync(new PagedRequest { PageSize = 200 }, ct);
        ViewBag.Suppliers = suppliers.Items.Select(s => new SelectListItem(s.Name, s.Id.ToString()));
    }

    private async Task<IEnumerable<SelectListItem>> GetCategorySelectListAsync(CancellationToken ct)
        => (await _categoryService.GetAllAsync(ct)).Select(c => new SelectListItem(c.Name, c.Id.ToString()));
}
