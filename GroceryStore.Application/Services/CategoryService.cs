using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class CategoryService : ICategoryService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public CategoryService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<CategoryDto>> CreateAsync(CreateCategoryDto dto, CancellationToken ct = default)
    {
        var nameExists = await _uow.Categories.ExistsAsync(c => c.Name == dto.Name, ct);
        if (nameExists)
            return Result<CategoryDto>.Failure("A category with this name already exists.");

        var category = new Category { Name = dto.Name, Description = dto.Description };
        await _uow.Categories.AddAsync(category, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<CategoryDto>.Success(_mapper.Map<CategoryDto>(category));
    }

    public async Task<Result<CategoryDto>> UpdateAsync(UpdateCategoryDto dto, CancellationToken ct = default)
    {
        var category = await _uow.Categories.GetByIdAsync(dto.Id, ct);
        if (category is null)
            return Result<CategoryDto>.Failure("Category not found.");

        var nameTaken = await _uow.Categories.ExistsAsync(c => c.Name == dto.Name && c.Id != dto.Id, ct);
        if (nameTaken)
            return Result<CategoryDto>.Failure("A category with this name already exists.");

        category.Name = dto.Name;
        category.Description = dto.Description;
        _uow.Categories.Update(category);
        await _uow.SaveChangesAsync(ct);

        return Result<CategoryDto>.Success(_mapper.Map<CategoryDto>(category));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var category = await _uow.Categories.GetByIdAsync(id, ct);
        if (category is null)
            return Result.Failure("Category not found.");

        var hasProducts = await _uow.Products.ExistsAsync(p => p.CategoryId == id, ct);
        if (hasProducts)
            return Result.Failure("This category cannot be deleted because it has products assigned to it.");

        _uow.Categories.Remove(category); // soft-deleted by the DbContext's SaveChanges override
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<CategoryDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var category = await _uow.Categories.GetByIdAsync(id, ct);
        return category is null ? null : _mapper.Map<CategoryDto>(category);
    }

    public async Task<PagedResult<CategoryDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.Categories.Query();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(c => c.Name.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CategoryDto>
        {
            Items = _mapper.Map<List<CategoryDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default)
    {
        var all = await _uow.Categories.Query()
            .Include(p=>p.Products)
            .ToListAsync(ct);

        return _mapper.Map<List<CategoryDto>>(all);
    }
}
