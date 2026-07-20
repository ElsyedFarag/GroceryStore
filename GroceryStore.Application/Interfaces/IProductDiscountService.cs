using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface IProductDiscountService
{
    Task<Result<ProductDiscountDto>> CreateAsync(CreateProductDiscountDto dto, CancellationToken ct = default);
    Task<Result<ProductDiscountDto>> UpdateAsync(UpdateProductDiscountDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<ProductDiscountDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductDiscountDto>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProductDiscountDto>> GetForProductAsync(int productId, CancellationToken ct = default);
}
