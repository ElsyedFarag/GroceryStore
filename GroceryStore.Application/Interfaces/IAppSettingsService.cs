using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Reads/writes the store-wide settings (name, contact info, auto-backup policy).
/// Implemented in Infrastructure by editing appsettings.json directly, so changes take effect
/// without a database migration and survive app restarts.
/// </summary>
public interface IAppSettingsService
{
    Task<StoreSettingsDto> GetAsync(CancellationToken ct = default);
    Task UpdateAsync(StoreSettingsDto settings, CancellationToken ct = default);
}
