using GroceryStore.Application.Common;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Uploads database backups to the store owner's own Google Drive, using their own Google Cloud
/// OAuth app credentials (entered in Settings). Implemented in Infrastructure by
/// GoogleDriveBackupService. Nothing here touches any Drive content except files this app itself
/// created (the "drive.file" OAuth scope) — it can never see or touch the rest of the owner's
/// Drive.
/// </summary>
public interface ICloudBackupService
{
    /// <summary>Whether a Google Drive account is currently connected (a valid stored token exists).</summary>
    Task<bool> IsConnectedAsync(CancellationToken ct = default);

    /// <summary>
    /// Runs the one-time Google sign-in/consent flow: opens the system's default browser on
    /// this machine and blocks until the person finishes (or cancels) there. Only needs to be
    /// done once per machine — the resulting token is then reused (and silently refreshed) for
    /// every future backup upload.
    /// </summary>
    Task<Result> ConnectAsync(string clientId, string clientSecret, CancellationToken ct = default);

    /// <summary>Forgets the stored Google Drive authorization for this machine.</summary>
    Task DisconnectAsync(CancellationToken ct = default);

    /// <summary>
    /// Uploads a backup file into a "Rawaj Backups" folder in the connected Google Drive
    /// (created automatically the first time). Does nothing (returns success) if cloud backup
    /// isn't enabled in Settings — safe to call unconditionally after every local backup.
    /// </summary>
    Task<Result> UploadBackupAsync(string filePath, CancellationToken ct = default);
}
