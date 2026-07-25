using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ProductService : IProductService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public ProductService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<ProductDto>> CreateAsync(CreateProductDto dto, CancellationToken ct = default)
    {
        if (dto.SellingPrice < dto.PurchasePrice)
            return Result<ProductDto>.Failure("سعر البيع لا يمكن أن يقل عن سعر الشراء.");

        if (dto.IsSoldByWeight && (dto.Barcode.Length != WeightBarcodeHelper.ItemCodeLength || !dto.Barcode.All(char.IsDigit)))
            return Result<ProductDto>.Failure($"المنتجات التي تُباع بالوزن تحتاج كود صنف مكوّن من {WeightBarcodeHelper.ItemCodeLength} أرقام كباركود (استخدم زر 'توليد').");

        var barcodeExists = await _uow.Products.ExistsAsync(p => p.Barcode == dto.Barcode, ct);
        if (barcodeExists)
            return Result<ProductDto>.Failure("يوجد منتج بنفس هذا الباركود بالفعل.");

        var categoryExists = await _uow.Categories.ExistsAsync(c => c.Id == dto.CategoryId, ct);
        if (!categoryExists)
            return Result<ProductDto>.Failure("الصنف المختار غير موجود.");

        var unitExists = await _uow.Units.ExistsAsync(u => u.Id == dto.UnitId, ct);
        if (!unitExists)
            return Result<ProductDto>.Failure("الوحدة المختارة غير موجودة.");

        if (dto.PreferredSupplierId.HasValue)
        {
            var supplierExists = await _uow.Suppliers.ExistsAsync(s => s.Id == dto.PreferredSupplierId.Value, ct);
            if (!supplierExists)
                return Result<ProductDto>.Failure("المورد المفضل المختار غير موجود.");
        }

        var product = new Product
        {
            Name = dto.Name,
            Barcode = dto.Barcode,
            Description = dto.Description,
            CategoryId = dto.CategoryId,
            UnitId = dto.UnitId,
            PurchasePrice = dto.PurchasePrice,
            SellingPrice = dto.SellingPrice,
            MinimumStock = dto.MinimumStock,
            ExpiryDate = dto.ExpiryDate,
            CurrentStock = 0,
            ImagePath = dto.ImagePath,
            IsActive = true,
            IsSoldByWeight = dto.IsSoldByWeight,
            IsTaxable = dto.IsTaxable,
            PreferredSupplierId = dto.PreferredSupplierId
        };

        await _uow.Products.AddAsync(product, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDto>.Success(await LoadDtoAsync(product.Id, ct));
    }

    public async Task<Result<ProductDto>> UpdateAsync(UpdateProductDto dto, CancellationToken ct = default)
    {
        if (dto.SellingPrice < dto.PurchasePrice)
            return Result<ProductDto>.Failure("سعر البيع لا يمكن أن يقل عن سعر الشراء.");

        if (dto.IsSoldByWeight && (dto.Barcode.Length != WeightBarcodeHelper.ItemCodeLength || !dto.Barcode.All(char.IsDigit)))
            return Result<ProductDto>.Failure($"المنتجات التي تُباع بالوزن تحتاج كود صنف مكوّن من {WeightBarcodeHelper.ItemCodeLength} أرقام كباركود (استخدم زر 'توليد').");

        var product = await _uow.Products.GetByIdAsync(dto.Id, ct);
        if (product is null)
            return Result<ProductDto>.Failure("المنتج غير موجود.");

        var barcodeTaken = await _uow.Products.ExistsAsync(p => p.Barcode == dto.Barcode && p.Id != dto.Id, ct);
        if (barcodeTaken)
            return Result<ProductDto>.Failure("يوجد منتج بنفس هذا الباركود بالفعل.");

        if (dto.PreferredSupplierId.HasValue)
        {
            var supplierExists = await _uow.Suppliers.ExistsAsync(s => s.Id == dto.PreferredSupplierId.Value, ct);
            if (!supplierExists)
                return Result<ProductDto>.Failure("المورد المفضل المختار غير موجود.");
        }

        product.Name = dto.Name;
        product.Barcode = dto.Barcode;
        product.Description = dto.Description;
        product.CategoryId = dto.CategoryId;
        product.UnitId = dto.UnitId;
        product.PurchasePrice = dto.PurchasePrice;
        product.SellingPrice = dto.SellingPrice;
        product.MinimumStock = dto.MinimumStock;
        product.ExpiryDate = dto.ExpiryDate;
        product.ImagePath = dto.ImagePath;
        product.IsActive = dto.IsActive;
        product.IsSoldByWeight = dto.IsSoldByWeight;
        product.IsTaxable = dto.IsTaxable;
        product.PreferredSupplierId = dto.PreferredSupplierId;

        _uow.Products.Update(product);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDto>.Success(await LoadDtoAsync(product.Id, ct));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct);
        if (product is null)
            return Result.Failure("المنتج غير موجود.");

        // Rule: prevent deletion if product has transactions (purchase/sale items or ledger entries).
        var hasPurchaseItems = await _uow.Products.Query()
            .Where(p => p.Id == id)
            .SelectMany(p => p.PurchaseInvoiceItems)
            .AnyAsync(ct);
        var hasSalesItems = await _uow.Products.Query()
            .Where(p => p.Id == id)
            .SelectMany(p => p.SalesInvoiceItems)
            .AnyAsync(ct);

        if (hasPurchaseItems || hasSalesItems)
            return Result.Failure("لا يمكن حذف هذا المنتج لأن له حركات شراء أو بيع. يمكنك إيقاف تفعيله بدلاً من ذلك.");

        _uow.Products.Remove(product);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<ProductDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.Query()
            .Include(p => p.Category)
            .Include(p => p.Unit)
            .Include(p => p.PreferredSupplier)
            .Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return product is null ? null : _mapper.Map<ProductDto>(product);
    }

    public async Task<ProductLookupDto?> GetByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        barcode = barcode?.Trim() ?? string.Empty;

        var product = await _uow.Products.Query()
            .Include(p => p.Unit)
            .Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit)
            .FirstOrDefaultAsync(p => p.Barcode == barcode && p.IsActive, ct);

        if (product is not null)
            return await BuildLookupDtoAsync(product, null, ct);

        // Not an exact match on the stored code — see if it's a scale/weight-embedded barcode instead.
        if (WeightBarcodeHelper.TryParse(barcode, out var itemCode, out var weightKg))
        {
            var weightProduct = await _uow.Products.Query()
                .Include(p => p.Unit)
                .Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit)
                .FirstOrDefaultAsync(p => p.Barcode == itemCode && p.IsSoldByWeight && p.IsActive, ct);

            if (weightProduct is not null)
                return await BuildLookupDtoAsync(weightProduct, weightKg, ct);
        }

        return null;
    }

    public async Task<IReadOnlyList<ProductLookupDto>> SearchLookupAsync(string? term, int take, CancellationToken ct = default)
    {
        term = term?.Trim();

        // Barcode-shaped terms (plain or weight-embedded) resolve to a single, precise match.
        if (!string.IsNullOrEmpty(term) && System.Text.RegularExpressions.Regex.IsMatch(term, @"^\d{5,14}$"))
        {
            var byBarcode = await GetByBarcodeAsync(term, ct);
            if (byBarcode is not null)
                return new[] { byBarcode };
        }

        var query = _uow.Products.Query().Include(p => p.Unit).Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit).Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(term))
            query = query.Where(p => p.Name.Contains(term) || p.Barcode.Contains(term));

        var products = await query.OrderBy(p => p.Name).Take(take).ToListAsync(ct);

        var results = new List<ProductLookupDto>(products.Count);
        foreach (var product in products)
            results.Add(await BuildLookupDtoAsync(product, null, ct));

        return results;
    }

    public async Task<string> GenerateBarcodeAsync(bool isSoldByWeight, CancellationToken ct = default)
    {
        // Extremely unlikely to collide, but check anyway and retry rather than trust randomness blindly.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var candidate = isSoldByWeight ? BarcodeGenerator.GenerateItemCode() : BarcodeGenerator.GenerateEan13();
            var taken = await _uow.Products.ExistsAsync(p => p.Barcode == candidate, ct);
            if (!taken) return candidate;
        }

        throw new InvalidOperationException("تعذر توليد باركود فريد بعد عدة محاولات.");
    }

    public async Task<PagedResult<ProductDto>> SearchAsync(PagedRequest request, int? categoryId = null, bool nearExpiryOnly = false, CancellationToken ct = default)
    {
        var query = _uow.Products.Query().Include(p => p.Category).Include(p => p.Unit).Include(p => p.PreferredSupplier)
            .Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit).AsQueryable();

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(p => p.Name.Contains(request.SearchTerm) || p.Barcode.Contains(request.SearchTerm));

        if (nearExpiryOnly)
        {
            var cutoff = DateTime.Today.AddDays(Product.NearExpiryWindowDays);
            query = query.Where(p => p.ExpiryDate != null && p.ExpiryDate.Value.Date <= cutoff);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ProductDto>
        {
            Items = _mapper.Map<List<ProductDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<ProductDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var product = await _uow.Products.Query()
            .Include(p => p.Category)
            .Include(p => p.Unit)
            .Include(p => p.PreferredSupplier)
            .Include(p => p.ProductUnits).ThenInclude(pu => pu.Unit)
            .FirstAsync(p => p.Id == id, ct);

        return _mapper.Map<ProductDto>(product);
    }

    /// <summary>Builds a POS lookup DTO for a product, pricing in any currently-running scheduled discount.</summary>
    private async Task<ProductLookupDto> BuildLookupDtoAsync(Product product, decimal? presetQuantity, CancellationToken ct)
    {
        var today = DateTime.Today;
        var candidateDiscounts = await _uow.ProductDiscounts.Query()
            .Where(d => d.ProductId == product.Id && d.IsActive && d.StartDate.Date <= today && d.EndDate.Date >= today)
            .ToListAsync(ct);

        // Pick whichever offer actually yields the lower price — Value alone isn't comparable
        // across discount types (a 20% offer isn't necessarily bigger than a flat 15 EGP off).
        var discount = candidateDiscounts
            .OrderBy(d => d.Apply(product.SellingPrice))
            .FirstOrDefault();

        var effectivePrice = discount?.Apply(product.SellingPrice);

        var saleUnits = product.ProductUnits
            .Select(pu => new ProductUnitDto(
                pu.Id, pu.ProductId, pu.UnitId, pu.Unit.Name, pu.Unit.Symbol,
                pu.ConversionFactor, pu.PurchasePrice, pu.SellingPrice,
                pu.PurchasePrice ?? product.PurchasePrice * pu.ConversionFactor,
                pu.SellingPrice ?? product.SellingPrice * pu.ConversionFactor,
                pu.IsDefaultForPurchase, pu.IsDefaultForSale))
            .ToList();

        return new ProductLookupDto(
            product.Id, product.ImagePath, product.Name, product.Barcode,
            product.SellingPrice, product.CurrentStock, product.Unit.Name,
            product.IsSoldByWeight, presetQuantity, effectivePrice, discount is not null,
            saleUnits);
    }
}
