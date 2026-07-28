using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.FileStorage;

/// <summary>
/// Stores files on local disk under {webRootPath}/uploads/{subFolder}/. Good enough for a single-server
/// deployment; swap this implementation (same interface) for a cloud-storage one if you scale out.
/// </summary>
public class LocalFileStorageService : IFileStorageService
{
    private readonly string _webRootPath;
    private readonly ILogger<LocalFileStorageService> _logger;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    // Product photos never need to be huge; this also caps how much disk/memory a single
    // upload can consume regardless of what the browser/client claims the file's size is.
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    public LocalFileStorageService(string webRootPath, ILogger<LocalFileStorageService> logger)
    {
        _webRootPath = webRootPath;
        _logger = logger;
    }

    public async Task<string> SaveAsync(Stream content, string originalFileName, string subFolder, CancellationToken ct = default)
    {
        var extension = Path.GetExtension(originalFileName);
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException($"نوع الملف '{extension}' غير مسموح به. الأنواع المسموحة: {string.Join(", ", AllowedExtensions)}");

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var folderPath = Path.Combine(_webRootPath, "uploads", subFolder);
        Directory.CreateDirectory(folderPath);

        var fullPath = Path.Combine(folderPath, fileName);
        try
        {
            await using (var fileStream = new FileStream(fullPath, FileMode.Create))
            {
                var buffer = new byte[81920];
                long totalRead = 0;
                int read;
                while ((read = await content.ReadAsync(buffer, ct)) > 0)
                {
                    totalRead += read;
                    if (totalRead > MaxFileSizeBytes)
                        throw new InvalidOperationException($"حجم الملف يتجاوز الحد الأقصى المسموح به ({MaxFileSizeBytes / (1024 * 1024)} ميجابايت).");

                    await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }
        }
        catch
        {
            if (File.Exists(fullPath))
                File.Delete(fullPath); // don't leave a truncated/partial file behind
            throw;
        }

        _logger.LogInformation("Saved uploaded file to {Path}", fullPath);

        // Web-relative path (forward slashes) for use directly in <img src="..."> and in Product.ImagePath.
        return $"/uploads/{subFolder}/{fileName}";
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return Task.CompletedTask;

        var fullPath = Path.Combine(_webRootPath, relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("Deleted uploaded file at {Path}", fullPath);
        }

        return Task.CompletedTask;
    }
}
