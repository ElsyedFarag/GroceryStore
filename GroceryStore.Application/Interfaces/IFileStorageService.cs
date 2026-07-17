namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Abstraction over "wherever product images physically live" so the Web layer doesn't need
/// to know if that's local disk, Azure Blob Storage, S3, etc. Implemented in Infrastructure.
/// </summary>
public interface IFileStorageService
{
    /// <summary>Saves a file stream under the given subfolder (e.g. "products") and returns a relative
    /// path suitable for storing in Product.ImagePath and for building a URL in views (e.g. "/uploads/products/xxx.jpg").</summary>
    Task<string> SaveAsync(Stream content, string originalFileName, string subFolder, CancellationToken ct = default);

    /// <summary>Deletes a previously saved file given the relative path returned by SaveAsync. No-op if it doesn't exist.</summary>
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
}
