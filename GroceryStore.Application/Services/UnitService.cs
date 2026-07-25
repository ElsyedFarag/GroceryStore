using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;

namespace GroceryStore.Application.Services;

public class UnitService : IUnitService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public UnitService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<UnitDto>> CreateAsync(CreateUnitDto dto, CancellationToken ct = default)
    {
        var exists = await _uow.Units.ExistsAsync(u => u.Name == dto.Name, ct);
        if (exists)
            return Result<UnitDto>.Failure("توجد وحدة بنفس هذا الاسم بالفعل.");

        var unit = new UnitOfMeasure { Name = dto.Name, Symbol = dto.Symbol };
        await _uow.Units.AddAsync(unit, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<UnitDto>.Success(_mapper.Map<UnitDto>(unit));
    }

    public async Task<Result<UnitDto>> UpdateAsync(UpdateUnitDto dto, CancellationToken ct = default)
    {
        var unit = await _uow.Units.GetByIdAsync(dto.Id, ct);
        if (unit is null)
            return Result<UnitDto>.Failure("الوحدة غير موجودة.");

        var nameTaken = await _uow.Units.ExistsAsync(u => u.Name == dto.Name && u.Id != dto.Id, ct);
        if (nameTaken)
            return Result<UnitDto>.Failure("توجد وحدة بنفس هذا الاسم بالفعل.");

        unit.Name = dto.Name;
        unit.Symbol = dto.Symbol;
        _uow.Units.Update(unit);
        await _uow.SaveChangesAsync(ct);

        return Result<UnitDto>.Success(_mapper.Map<UnitDto>(unit));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var unit = await _uow.Units.GetByIdAsync(id, ct);
        if (unit is null)
            return Result.Failure("الوحدة غير موجودة.");

        // Checking only Products.UnitId here used to miss two other places a unit can be
        // referenced: as an alternate unit on ProductUnit (e.g. "Carton" for a product whose
        // base unit is "Piece"), and on historical SalesInvoiceItems that were sold using this
        // unit. Deleting it while either of those still pointed at it left an orphaned foreign
        // key — the invoice's unit navigation would come back null when reloaded later, which is
        // exactly why the unit column showed up blank on old invoices' details pages.
        var inUseByProduct = await _uow.Products.ExistsAsync(p => p.UnitId == id, ct);
        if (inUseByProduct)
            return Result.Failure("لا يمكن حذف هذه الوحدة لأنها مستخدمة كوحدة أساسية في منتج واحد أو أكثر.");

        var inUseAsAlternateUnit = await _uow.ProductUnits.ExistsAsync(pu => pu.UnitId == id, ct);
        if (inUseAsAlternateUnit)
            return Result.Failure("لا يمكن حذف هذه الوحدة لأنها مستخدمة كوحدة بديلة (مثل الكرتونة) لمنتج واحد أو أكثر.");

        var usedInPastSales = await _uow.SalesInvoiceItems.ExistsAsync(i => i.UnitId == id, ct);
        if (usedInPastSales)
            return Result.Failure("لا يمكن حذف هذه الوحدة لأنها مستخدمة في فواتير مبيعات سابقة.");

        _uow.Units.Remove(unit);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<UnitDto>> GetAllAsync(CancellationToken ct = default)
    {
        var all = await _uow.Units.GetAllAsync(ct);
        return _mapper.Map<List<UnitDto>>(all);
    }
}
