using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ProductDiscountService : IProductDiscountService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public ProductDiscountService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<ProductDiscountDto>> CreateAsync(CreateProductDiscountDto dto, CancellationToken ct = default)
    {
        var productExists = await _uow.Products.ExistsAsync(p => p.Id == dto.ProductId, ct);
        if (!productExists)
            return Result<ProductDiscountDto>.Failure("Product not found.");

        var discount = new ProductDiscount
        {
            ProductId = dto.ProductId,
            Type = dto.Type,
            Value = dto.Value,
            StartDate = dto.StartDate.Date,
            EndDate = dto.EndDate.Date,
            Notes = dto.Notes,
            IsActive = true
        };

        await _uow.ProductDiscounts.AddAsync(discount, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDiscountDto>.Success(await LoadDtoAsync(discount.Id, ct));
    }

    public async Task<Result<ProductDiscountDto>> UpdateAsync(UpdateProductDiscountDto dto, CancellationToken ct = default)
    {
        var discount = await _uow.ProductDiscounts.GetByIdAsync(dto.Id, ct);
        if (discount is null)
            return Result<ProductDiscountDto>.Failure("Discount not found.");

        var productExists = await _uow.Products.ExistsAsync(p => p.Id == dto.ProductId, ct);
        if (!productExists)
            return Result<ProductDiscountDto>.Failure("Product not found.");

        discount.ProductId = dto.ProductId;
        discount.Type = dto.Type;
        discount.Value = dto.Value;
        discount.StartDate = dto.StartDate.Date;
        discount.EndDate = dto.EndDate.Date;
        discount.IsActive = dto.IsActive;
        discount.Notes = dto.Notes;

        _uow.ProductDiscounts.Update(discount);
        await _uow.SaveChangesAsync(ct);

        return Result<ProductDiscountDto>.Success(await LoadDtoAsync(discount.Id, ct));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var discount = await _uow.ProductDiscounts.GetByIdAsync(id, ct);
        if (discount is null)
            return Result.Failure("Discount not found.");

        _uow.ProductDiscounts.Remove(discount);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<ProductDiscountDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var discount = await _uow.ProductDiscounts.Query()
            .Include(d => d.Product)
            .FirstOrDefaultAsync(d => d.Id == id, ct);

        return discount is null ? null : _mapper.Map<ProductDiscountDto>(discount);
    }

    public async Task<IReadOnlyList<ProductDiscountDto>> GetAllAsync(CancellationToken ct = default)
    {
        var discounts = await _uow.ProductDiscounts.Query()
            .Include(d => d.Product)
            .OrderByDescending(d => d.StartDate)
            .ToListAsync(ct);

        return _mapper.Map<List<ProductDiscountDto>>(discounts);
    }

    public async Task<IReadOnlyList<ProductDiscountDto>> GetForProductAsync(int productId, CancellationToken ct = default)
    {
        var discounts = await _uow.ProductDiscounts.Query()
            .Include(d => d.Product)
            .Where(d => d.ProductId == productId)
            .OrderByDescending(d => d.StartDate)
            .ToListAsync(ct);

        return _mapper.Map<List<ProductDiscountDto>>(discounts);
    }

    private async Task<ProductDiscountDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var discount = await _uow.ProductDiscounts.Query()
            .Include(d => d.Product)
            .FirstAsync(d => d.Id == id, ct);

        return _mapper.Map<ProductDiscountDto>(discount);
    }
}
