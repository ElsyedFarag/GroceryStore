using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ProductUnitService : IProductUnitService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public ProductUnitService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<ProductUnitDto>> CreateAsync(CreateProductUnitDto dto, CancellationToken ct = default)
    {
        if (dto.ConversionFactor <= 0)
            return Result<ProductUnitDto>.Failure("معامل التحويل يجب أن يكون أكبر من صفر.");

        var product = await _uow.Products.GetByIdAsync(dto.ProductId, ct);
        if (product is null)
            return Result<ProductUnitDto>.Failure("المنتج غير موجود.");

        if (dto.UnitId == product.UnitId)
            return Result<ProductUnitDto>.Failure("هذه هي وحدة المنتج الأساسية بالفعل؛ اختر وحدة إضافية مختلفة (مثل الكرتونة).");

        var unitExists = await _uow.Units.ExistsAsync(u => u.Id == dto.UnitId, ct);
        if (!unitExists)
            return Result<ProductUnitDto>.Failure("الوحدة المختارة غير موجودة.");

        var duplicate = await _uow.ProductUnits.ExistsAsync(pu => pu.ProductId == dto.ProductId && pu.UnitId == dto.UnitId, ct);
        if (duplicate)
            return Result<ProductUnitDto>.Failure("هذه الوحدة مضافة بالفعل لهذا المنتج.");

        var entity = new ProductUnit
        {
            ProductId = dto.ProductId,
            UnitId = dto.UnitId,
            ConversionFactor = dto.ConversionFactor,
            PurchasePrice = dto.PurchasePrice,
            SellingPrice = dto.SellingPrice,
            IsDefaultForPurchase = dto.IsDefaultForPurchase,
            IsDefaultForSale = dto.IsDefaultForSale
        };

        await _uow.ProductUnits.AddAsync(entity, ct);
        await _uow.SaveChangesAsync(ct);

        if (dto.IsDefaultForPurchase || dto.IsDefaultForSale)
            await ClearOtherDefaultsAsync(dto.ProductId, entity.Id, dto.IsDefaultForPurchase, dto.IsDefaultForSale, ct);

        return Result<ProductUnitDto>.Success(await LoadDtoAsync(entity.Id, ct));
    }

    public async Task<Result<ProductUnitDto>> UpdateAsync(UpdateProductUnitDto dto, CancellationToken ct = default)
    {
        if (dto.ConversionFactor <= 0)
            return Result<ProductUnitDto>.Failure("معامل التحويل يجب أن يكون أكبر من صفر.");

        var entity = await _uow.ProductUnits.GetByIdAsync(dto.Id, ct);
        if (entity is null)
            return Result<ProductUnitDto>.Failure("وحدة المنتج غير موجودة.");

        entity.ConversionFactor = dto.ConversionFactor;
        entity.PurchasePrice = dto.PurchasePrice;
        entity.SellingPrice = dto.SellingPrice;
        entity.IsDefaultForPurchase = dto.IsDefaultForPurchase;
        entity.IsDefaultForSale = dto.IsDefaultForSale;

        _uow.ProductUnits.Update(entity);
        await _uow.SaveChangesAsync(ct);

        if (dto.IsDefaultForPurchase || dto.IsDefaultForSale)
            await ClearOtherDefaultsAsync(entity.ProductId, entity.Id, dto.IsDefaultForPurchase, dto.IsDefaultForSale, ct);

        return Result<ProductUnitDto>.Success(await LoadDtoAsync(entity.Id, ct));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await _uow.ProductUnits.GetByIdAsync(id, ct);
        if (entity is null)
            return Result.Failure("وحدة المنتج غير موجودة.");

        // Purchase/sales lines snapshot ConversionFactor at the time, so past invoices stay
        // correct even after this ProductUnit itself is removed — safe to hard-delete.
        _uow.ProductUnits.Remove(entity);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<ProductUnitDto>> GetForProductAsync(int productId, CancellationToken ct = default)
    {
        var units = await _uow.ProductUnits.Query()
            .Include(pu => pu.Unit)
            .Include(pu => pu.Product)
            .Where(pu => pu.ProductId == productId)
            .OrderBy(pu => pu.ConversionFactor)
            .ToListAsync(ct);

        return _mapper.Map<List<ProductUnitDto>>(units);
    }

    /// <summary>Only one ProductUnit per product can be the default purchase unit, and only one the default sale unit.</summary>
    private async Task ClearOtherDefaultsAsync(int productId, int keepId, bool clearPurchase, bool clearSale, CancellationToken ct)
    {
        var others = await _uow.ProductUnits.Query()
            .Where(pu => pu.ProductId == productId && pu.Id != keepId)
            .ToListAsync(ct);

        foreach (var other in others)
        {
            var changed = false;
            if (clearPurchase && other.IsDefaultForPurchase) { other.IsDefaultForPurchase = false; changed = true; }
            if (clearSale && other.IsDefaultForSale) { other.IsDefaultForSale = false; changed = true; }
            if (changed) _uow.ProductUnits.Update(other);
        }

        await _uow.SaveChangesAsync(ct);
    }

    private async Task<ProductUnitDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var entity = await _uow.ProductUnits.Query()
            .Include(pu => pu.Unit)
            .Include(pu => pu.Product)
            .FirstAsync(pu => pu.Id == id, ct);

        return _mapper.Map<ProductUnitDto>(entity);
    }
}
