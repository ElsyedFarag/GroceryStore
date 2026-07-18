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
            return Result<ProductDto>.Failure("Selling price cannot be less than purchase price.");

        var barcodeExists = await _uow.Products.ExistsAsync(p => p.Barcode == dto.Barcode, ct);
        if (barcodeExists)
            return Result<ProductDto>.Failure("A product with this barcode already exists.");

        var categoryExists = await _uow.Categories.ExistsAsync(c => c.Id == dto.CategoryId, ct);
        if (!categoryExists)
            return Result<ProductDto>.Failure("Selected category does not exist.");

        var unitExists = await _uow.Units.ExistsAsync(u => u.Id == dto.UnitId, ct);
        if (!unitExists)
            return Result<ProductDto>.Failure("Selected unit does not exist.");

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
            IsActive = true
        };

        await _uow.Products.AddAsync(product, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDto>.Success(await LoadDtoAsync(product.Id, ct));
    }

    public async Task<Result<ProductDto>> UpdateAsync(UpdateProductDto dto, CancellationToken ct = default)
    {
        if (dto.SellingPrice < dto.PurchasePrice)
            return Result<ProductDto>.Failure("Selling price cannot be less than purchase price.");

        var product = await _uow.Products.GetByIdAsync(dto.Id, ct);
        if (product is null)
            return Result<ProductDto>.Failure("Product not found.");

        var barcodeTaken = await _uow.Products.ExistsAsync(p => p.Barcode == dto.Barcode && p.Id != dto.Id, ct);
        if (barcodeTaken)
            return Result<ProductDto>.Failure("A product with this barcode already exists.");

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

        _uow.Products.Update(product);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDto>.Success(await LoadDtoAsync(product.Id, ct));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct);
        if (product is null)
            return Result.Failure("Product not found.");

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
            return Result.Failure("This product cannot be deleted because it has purchase or sales transactions. Consider deactivating it instead.");

        _uow.Products.Remove(product);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<ProductDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.Query()
            .Include(p => p.Category)
            .Include(p => p.Unit)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return product is null ? null : _mapper.Map<ProductDto>(product);
    }

    public async Task<ProductLookupDto?> GetByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        var product = await _uow.Products.Query()
            .Include(p => p.Unit)
            .FirstOrDefaultAsync(p => p.Barcode == barcode && p.IsActive, ct);

        return product is null ? null : _mapper.Map<ProductLookupDto>(product);
    }

    public async Task<PagedResult<ProductDto>> SearchAsync(PagedRequest request, int? categoryId = null, bool nearExpiryOnly = false, CancellationToken ct = default)
    {
        var query = _uow.Products.Query().Include(p => p.Category).Include(p => p.Unit).AsQueryable();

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
            .FirstAsync(p => p.Id == id, ct);

        return _mapper.Map<ProductDto>(product);
    }
}
