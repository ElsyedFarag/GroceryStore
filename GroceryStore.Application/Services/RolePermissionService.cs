using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;

namespace GroceryStore.Application.Services;

public class RolePermissionService : IRolePermissionService
{
    private readonly IUnitOfWork _unitOfWork;

    public RolePermissionService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyDictionary<string, string[]>> GetAllAsync(CancellationToken ct = default)
    {
        var all = await _unitOfWork.RolePermissionEntries.GetAllAsync(ct);

        return all
            .GroupBy(r => r.RoleName)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Permission).ToArray());
    }

    public async Task SetRolePermissionsAsync(string roleName, IReadOnlyCollection<string> permissions, CancellationToken ct = default)
    {
        var existing = await _unitOfWork.RolePermissionEntries.FindAsync(r => r.RoleName == roleName, ct);

        var desired = permissions.Distinct().ToHashSet();
        var current = existing.ToDictionary(r => r.Permission);

        // Remove grants that are no longer checked.
        foreach (var entry in existing)
        {
            if (!desired.Contains(entry.Permission))
                _unitOfWork.RolePermissionEntries.Remove(entry);
        }

        // Add newly-checked grants that don't already exist.
        foreach (var permission in desired)
        {
            if (!current.ContainsKey(permission))
                await _unitOfWork.RolePermissionEntries.AddAsync(new RolePermission { RoleName = roleName, Permission = permission }, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }
}
