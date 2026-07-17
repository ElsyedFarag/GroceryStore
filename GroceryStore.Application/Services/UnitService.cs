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
            return Result<UnitDto>.Failure("A unit with this name already exists.");

        var unit = new UnitOfMeasure { Name = dto.Name, Symbol = dto.Symbol };
        await _uow.Units.AddAsync(unit, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<UnitDto>.Success(_mapper.Map<UnitDto>(unit));
    }

    public async Task<Result<UnitDto>> UpdateAsync(UpdateUnitDto dto, CancellationToken ct = default)
    {
        var unit = await _uow.Units.GetByIdAsync(dto.Id, ct);
        if (unit is null)
            return Result<UnitDto>.Failure("Unit not found.");

        var nameTaken = await _uow.Units.ExistsAsync(u => u.Name == dto.Name && u.Id != dto.Id, ct);
        if (nameTaken)
            return Result<UnitDto>.Failure("A unit with this name already exists.");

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
            return Result.Failure("Unit not found.");

        var inUse = await _uow.Products.ExistsAsync(p => p.UnitId == id, ct);
        if (inUse)
            return Result.Failure("This unit cannot be deleted because it is used by one or more products.");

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
