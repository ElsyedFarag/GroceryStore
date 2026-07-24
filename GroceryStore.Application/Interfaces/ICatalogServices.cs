using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface ICategoryService
{
    Task<Result<CategoryDto>> CreateAsync(CreateCategoryDto dto, CancellationToken ct = default);
    Task<Result<CategoryDto>> UpdateAsync(UpdateCategoryDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<CategoryDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<CategoryDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default);
}

public interface IUnitService
{
    Task<Result<UnitDto>> CreateAsync(CreateUnitDto dto, CancellationToken ct = default);
    Task<Result<UnitDto>> UpdateAsync(UpdateUnitDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<UnitDto>> GetAllAsync(CancellationToken ct = default);
}

/// <summary>Manages the extra units (e.g. "Carton") a product can be bought/sold in besides its base unit.</summary>
public interface IProductUnitService
{
    Task<Result<ProductUnitDto>> CreateAsync(CreateProductUnitDto dto, CancellationToken ct = default);
    Task<Result<ProductUnitDto>> UpdateAsync(UpdateProductUnitDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductUnitDto>> GetForProductAsync(int productId, CancellationToken ct = default);
}

public interface IProductService
{
    Task<Result<ProductDto>> CreateAsync(CreateProductDto dto, CancellationToken ct = default);
    Task<Result<ProductDto>> UpdateAsync(UpdateProductDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<ProductDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ProductLookupDto?> GetByBarcodeAsync(string barcode, CancellationToken ct = default);
    Task<PagedResult<ProductDto>> SearchAsync(PagedRequest request, int? categoryId = null, bool nearExpiryOnly = false, CancellationToken ct = default);

    /// <summary>POS-facing search: tries an exact/weight-embedded barcode match first, then falls back to a name/barcode text search. Includes live discount pricing.</summary>
    Task<IReadOnlyList<ProductLookupDto>> SearchLookupAsync(string? term, int take, CancellationToken ct = default);

    /// <summary>Generates a unique, unused barcode for a product that doesn't have one from the manufacturer. Pass isSoldByWeight=true for a short 5-digit item code instead of a full EAN-13.</summary>
    Task<string> GenerateBarcodeAsync(bool isSoldByWeight, CancellationToken ct = default);
}
