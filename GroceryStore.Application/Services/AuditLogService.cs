using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public AuditLogService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogFilterDto filter, CancellationToken ct = default)
    {
        var query = _uow.AuditLogs.Query();

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
            query = query.Where(a => a.EntityName == filter.EntityName);

        if (!string.IsNullOrWhiteSpace(filter.UserId))
            query = query.Where(a => a.UserId == filter.UserId);

        if (filter.FromDate.HasValue)
            query = query.Where(a => a.Timestamp >= filter.FromDate.Value.Date);

        if (filter.ToDate.HasValue)
            query = query.Where(a => a.Timestamp < filter.ToDate.Value.Date.AddDays(1));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>
        {
            Items = _mapper.Map<List<AuditLogDto>>(items),
            TotalCount = total,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetForEntityAsync(string entityName, int entityId, CancellationToken ct = default)
    {
        var items = await _uow.AuditLogs.Query()
            .Where(a => a.EntityName == entityName && a.EntityId == entityId)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(ct);

        return _mapper.Map<List<AuditLogDto>>(items);
    }

    public async Task<IReadOnlyList<string>> GetEntityNamesAsync(CancellationToken ct = default)
    {
        return await _uow.AuditLogs.Query()
            .Select(a => a.EntityName)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(ct);
    }
}
