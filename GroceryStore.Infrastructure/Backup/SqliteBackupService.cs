using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Backup;

/// <summary>
/// SQLite backups are just a copy of the single .db file — no server-side BACKUP/RESTORE
/// statements needed. We use SQLite's own online backup API (via a second connection) rather
/// than a plain File.Copy, so a backup taken while the app is running is always consistent
/// even if something is mid-write at that instant.
/// </summary>
public class SqliteBackupService : IDatabaseBackupService
{
    private readonly string _connectionString;
    private readonly string _databaseName;
    private readonly IOptionsMonitor<BackupOptions> _backupOptions;
    private readonly ILogger<SqliteBackupService> _logger;

    private string _backupDirectory => Environment.ExpandEnvironmentVariables(_backupOptions.CurrentValue.Directory);

    public SqliteBackupService(IConfiguration configuration, IOptionsMonitor<BackupOptions> backupOptions, ILogger<SqliteBackupService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _backupOptions = backupOptions;
        _logger = logger;

        var builder = new SqliteConnectionStringBuilder(_connectionString);
        _databaseName = Path.GetFileNameWithoutExtension(builder.DataSource);
    }

    public async Task<BackupResult> CreateBackupAsync(CancellationToken ct = default)
    {
        var fileName = $"{_databaseName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.db";
        var fullPath = Path.Combine(_backupDirectory, fileName);
        Directory.CreateDirectory(_backupDirectory);

        await using var source = new SqliteConnection(_connectionString);
        await source.OpenAsync(ct);

        await using var destination = new SqliteConnection($"Data Source={fullPath}");
        await destination.OpenAsync(ct);

        // SQLite's native online backup: safe to run while the app is using the source database.
        source.BackupDatabase(destination);

        _logger.LogInformation("Database backup created at {Path}", fullPath);

        var fileInfo = new FileInfo(fullPath);
        return new BackupResult(fullPath, DateTime.UtcNow, fileInfo.Exists ? fileInfo.Length : 0);
    }

    public async Task RestoreBackupAsync(string backupFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(backupFilePath))
            throw new FileNotFoundException("Backup file not found.", backupFilePath);

        var builder = new SqliteConnectionStringBuilder(_connectionString);
        var targetPath = builder.DataSource;

        // All open connections/pools to the live database must be released before we can
        // overwrite its file on disk.
        SqliteConnection.ClearAllPools();

        await using (var backup = new SqliteConnection($"Data Source={backupFilePath}"))
        await using (var destination = new SqliteConnection(_connectionString))
        {
            await backup.OpenAsync(ct);
            await destination.OpenAsync(ct);
            backup.BackupDatabase(destination);
        }

        SqliteConnection.ClearAllPools();
        _logger.LogWarning("Database {Database} was restored from {Path}", _databaseName, backupFilePath);
    }

    public Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(_backupDirectory))
            return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        var files = Directory.GetFiles(_backupDirectory, "*.db")
            .OrderByDescending(f => File.GetCreationTimeUtc(f))
            .ToList();

        return Task.FromResult<IReadOnlyList<string>>(files);
    }

    public Task<IReadOnlyList<BackupFileDto>> ListBackupDetailsAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(_backupDirectory))
            return Task.FromResult<IReadOnlyList<BackupFileDto>>(Array.Empty<BackupFileDto>());

        var files = Directory.GetFiles(_backupDirectory, "*.db")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.CreationTimeUtc)
            .Select(f => new BackupFileDto(f.Name, f.FullName, f.Length, f.CreationTimeUtc))
            .ToList();

        return Task.FromResult<IReadOnlyList<BackupFileDto>>(files);
    }

    public Task DeleteBackupAsync(string fileName, CancellationToken ct = default)
    {
        // fileName comes from user input (a delete button in the UI) — resolve it strictly inside
        // _backupDirectory so a crafted name like "..\\..\\appsettings.json" can't escape it.
        var safeName = Path.GetFileName(fileName);
        var fullPath = Path.Combine(_backupDirectory, safeName);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("Backup file deleted: {Path}", fullPath);
        }

        return Task.CompletedTask;
    }

    public async Task ApplyRetentionAsync(int keepCount, CancellationToken ct = default)
    {
        if (keepCount <= 0) return;

        var details = await ListBackupDetailsAsync(ct);
        var toDelete = details.OrderByDescending(f => f.CreatedAtUtc).Skip(keepCount);

        foreach (var file in toDelete)
        {
            await DeleteBackupAsync(file.FileName, ct);
        }
    }
}
