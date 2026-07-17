namespace GroceryStore.Application.Interfaces;

public record BackupResult(string FilePath, DateTime CreatedAt, long FileSizeBytes);

/// <summary>Database backup/restore using SQL Server's native BACKUP/RESTORE DATABASE statements.</summary>
public interface IDatabaseBackupService
{
    Task<BackupResult> CreateBackupAsync(CancellationToken ct = default);
    Task RestoreBackupAsync(string backupFilePath, CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken ct = default);
}
