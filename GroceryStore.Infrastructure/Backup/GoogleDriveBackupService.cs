using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;
using Google.Apis.Util.Store;
using GroceryStore.Application.Common;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace GroceryStore.Infrastructure.Backup;

/// <summary>
/// See ICloudBackupService's doc comment for the overall design. The OAuth token (once
/// obtained via ConnectAsync) is cached on disk under
/// %LOCALAPPDATA%\GroceryStorePOS\google-drive-credentials\ using Google's own FileDataStore —
/// the same mechanism used by Google's official .NET quickstart samples. Access tokens refresh
/// silently in the background using the stored refresh token; only the very first ConnectAsync
/// call ever needs to pop up a browser window.
/// </summary>
public class GoogleDriveBackupService : ICloudBackupService
{
    private const string AppFolderName = "Rawaj Backups";
    private const string TokenUserId = "rawaj-store-owner";
    private static readonly string[] Scopes = { DriveService.Scope.DriveFile };

    private readonly IAppSettingsService _settingsService;
    private readonly string _tokenStorePath;
    private readonly ILogger<GoogleDriveBackupService> _logger;

    public GoogleDriveBackupService(IAppSettingsService settingsService, string appDataDirectory, ILogger<GoogleDriveBackupService> logger)
    {
        _settingsService = settingsService;
        _tokenStorePath = Path.Combine(appDataDirectory, "google-drive-credentials");
        _logger = logger;
    }

    public async Task<bool> IsConnectedAsync(CancellationToken ct = default)
    {
        try
        {
            var store = new FileDataStore(_tokenStorePath, true);
            var token = await store.GetAsync<TokenResponse>(TokenUserId);
            return token is not null;
        }
        catch
        {
            return false;
        }
    }

    public async Task<Result> ConnectAsync(string clientId, string clientSecret, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            return Result.Failure("يجب إدخال Client ID و Client Secret أولاً.");

        try
        {
            var secrets = new ClientSecrets { ClientId = clientId.Trim(), ClientSecret = clientSecret.Trim() };
            var store = new FileDataStore(_tokenStorePath, true);

            // Opens the system's default browser on THIS machine for the Google consent screen
            // (loopback redirect - no fixed redirect URI needed for a "Desktop app" OAuth client),
            // then blocks until the person finishes there.
            await GoogleWebAuthorizationBroker.AuthorizeAsync(secrets, Scopes, TokenUserId, ct, store);

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google Drive connect failed.");
            return Result.Failure($"تعذّر الاتصال بحساب Google Drive: {ex.Message}");
        }
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        try
        {
            var store = new FileDataStore(_tokenStorePath, true);
            await store.DeleteAsync<TokenResponse>(TokenUserId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed clearing stored Google Drive token.");
        }
    }

    public async Task<Result> UploadBackupAsync(string filePath, CancellationToken ct = default)
    {
        var settings = await _settingsService.GetAsync(ct);
        if (!settings.GoogleDriveBackupEnabled)
            return Result.Success(); // feature turned off — silently a no-op, not an error

        if (!File.Exists(filePath))
            return Result.Failure("ملف النسخة الاحتياطية غير موجود.");

        if (string.IsNullOrWhiteSpace(settings.GoogleDriveClientId) || string.IsNullOrWhiteSpace(settings.GoogleDriveClientSecret))
            return Result.Failure("إعدادات Google Drive غير مكتملة (Client ID / Client Secret).");

        try
        {
            var store = new FileDataStore(_tokenStorePath, true);

            // Only proceed if a token already exists — never let an unattended background job
            // (the auto-backup timer) silently try to pop up a browser window. If nothing is
            // connected yet, fail with a clear message pointing at the Settings screen instead.
            var existingToken = await store.GetAsync<TokenResponse>(TokenUserId);
            if (existingToken is null)
                return Result.Failure("لم يتم الاتصال بحساب Google Drive بعد. من فضلك اضغط 'الاتصال بـ Google Drive' من شاشة الإعدادات أولاً.");

            var secrets = new ClientSecrets { ClientId = settings.GoogleDriveClientId.Trim(), ClientSecret = settings.GoogleDriveClientSecret.Trim() };

            // Silently reuses/refreshes the stored token via the same store/user - won't prompt
            // since a token is already present.
            var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(secrets, Scopes, TokenUserId, ct, store);

            using var driveService = new DriveService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "Rawaj POS"
            });

            var folderId = await GetOrCreateBackupFolderAsync(driveService, ct);

            var fileMetadata = new DriveFile
            {
                Name = Path.GetFileName(filePath),
                Parents = new List<string> { folderId }
            };

            await using var stream = File.OpenRead(filePath);
            var request = driveService.Files.Create(fileMetadata, stream, "application/octet-stream");
            request.Fields = "id";
            var uploadResult = await request.UploadAsync(ct);

            if (uploadResult.Status != UploadStatus.Completed)
            {
                _logger.LogError(uploadResult.Exception, "Google Drive backup upload did not complete.");
                return Result.Failure($"فشل رفع النسخة الاحتياطية إلى Google Drive: {uploadResult.Exception?.Message}");
            }

            _logger.LogInformation("Backup {FileName} uploaded to Google Drive.", Path.GetFileName(filePath));
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google Drive backup upload failed.");
            return Result.Failure($"فشل رفع النسخة الاحتياطية إلى Google Drive: {ex.Message}");
        }
    }

    /// <summary>Finds (or creates, the first time) the app's dedicated backups folder in Drive.</summary>
    private static async Task<string> GetOrCreateBackupFolderAsync(DriveService driveService, CancellationToken ct)
    {
        var listRequest = driveService.Files.List();
        listRequest.Q = $"name = '{AppFolderName}' and mimeType = 'application/vnd.google-apps.folder' and trashed = false";
        listRequest.Fields = "files(id, name)";
        listRequest.Spaces = "drive";

        var result = await listRequest.ExecuteAsync(ct);
        var existing = result.Files?.FirstOrDefault();
        if (existing is not null) return existing.Id;

        var folderMetadata = new DriveFile
        {
            Name = AppFolderName,
            MimeType = "application/vnd.google-apps.folder"
        };
        var createRequest = driveService.Files.Create(folderMetadata);
        createRequest.Fields = "id";
        var folder = await createRequest.ExecuteAsync(ct);
        return folder.Id;
    }
}
