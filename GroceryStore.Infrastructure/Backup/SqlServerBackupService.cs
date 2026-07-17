using GroceryStore.Application.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.Backup;

/// <summary>
/// Uses SQL Server's native BACKUP DATABASE / RESTORE DATABASE T-SQL statements.
/// Requires the SQL Server service account to have write access to BackupDirectory
/// (a path on the *database server*, not necessarily the web server, unless they're the same box).
/// </summary>
public class SqlServerBackupService : IDatabaseBackupService
{
    private readonly string _connectionString;
    private readonly string _databaseName;
    private readonly string _backupDirectory;
    private readonly ILogger<SqlServerBackupService> _logger;

    public SqlServerBackupService(IConfiguration configuration, ILogger<SqlServerBackupService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _logger = logger;

        var builder = new SqlConnectionStringBuilder(_connectionString);
        _databaseName = builder.InitialCatalog;
        _backupDirectory = configuration["Backup:Directory"] ?? "C:\\GroceryStoreBackups";
    }

    public async Task<BackupResult> CreateBackupAsync(CancellationToken ct = default)
    {
        var fileName = $"{_databaseName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak";
        var fullPath = Path.Combine(_backupDirectory, fileName);

        // Directory.CreateDirectory only works if this app runs on the same machine as SQL Server;
        // otherwise the DBA needs to pre-create/share _backupDirectory on the DB server itself.
        Directory.CreateDirectory(_backupDirectory);

        var sql = $"BACKUP DATABASE [{_databaseName}] TO DISK = @path WITH FORMAT, INIT, NAME = @name, COMPRESSION;";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 600 };
        command.Parameters.AddWithValue("@path", fullPath);
        command.Parameters.AddWithValue("@name", $"{_databaseName}-Full Backup");

        await command.ExecuteNonQueryAsync(ct);
        _logger.LogInformation("Database backup created at {Path}", fullPath);

        var fileInfo = new FileInfo(fullPath);
        return new BackupResult(fullPath, DateTime.UtcNow, fileInfo.Exists ? fileInfo.Length : 0);
    }

    public async Task RestoreBackupAsync(string backupFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(backupFilePath))
            throw new FileNotFoundException("Backup file not found.", backupFilePath);

        // RESTORE DATABASE requires exclusive access - switch to SINGLE_USER first, then back to MULTI_USER.
        var sql = $"""
            ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            RESTORE DATABASE [{_databaseName}] FROM DISK = @path WITH REPLACE;
            ALTER DATABASE [{_databaseName}] SET MULTI_USER;
            """;

        // Restoring the database you're connected to requires connecting to `master` instead.
        var masterConnectionString = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = "master" }.ConnectionString;

        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 600 };
        command.Parameters.AddWithValue("@path", backupFilePath);

        await command.ExecuteNonQueryAsync(ct);
        _logger.LogWarning("Database {Database} was restored from {Path}", _databaseName, backupFilePath);
    }

    public Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(_backupDirectory))
            return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        var files = Directory.GetFiles(_backupDirectory, "*.bak")
            .OrderByDescending(f => File.GetCreationTimeUtc(f))
            .ToList();

        return Task.FromResult<IReadOnlyList<string>>(files);
    }
}
