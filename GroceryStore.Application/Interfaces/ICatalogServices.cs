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

public interface IProductService
{
    Task<Result<ProductDto>> CreateAsync(CreateProductDto dto, CancellationToken ct = default);
    Task<Result<ProductDto>> UpdateAsync(UpdateProductDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<ProductDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ProductLookupDto?> GetByBarcodeAsync(string barcode, CancellationToken ct = default);
    Task<PagedResult<ProductDto>> SearchAsync(PagedRequest request, int? categoryId = null, bool nearExpiryOnly = false, CancellationToken ct = default);
}
