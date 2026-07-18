using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public record BackupResult(string FilePath, DateTime CreatedAt, long FileSizeBytes);

/// <summary>Database backup/restore using SQL Server's native BACKUP/RESTORE DATABASE statements.</summary>
public interface IDatabaseBackupService
{
    Task<BackupResult> CreateBackupAsync(CancellationToken ct = default);
    Task RestoreBackupAsync(string backupFilePath, CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BackupFileDto>> ListBackupDetailsAsync(CancellationToken ct = default);
    Task DeleteBackupAsync(string fileName, CancellationToken ct = default);

    /// <summary>Deletes the oldest backups beyond <paramref name="keepCount"/>. Used by the auto-backup job.</summary>
    Task ApplyRetentionAsync(int keepCount, CancellationToken ct = default);
}
