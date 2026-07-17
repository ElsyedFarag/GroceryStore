using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Backup;
using GroceryStore.Infrastructure.BackgroundJobs;
using GroceryStore.Infrastructure.FileStorage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure;

public static class DependencyInjection
{
    /// <param name="webRootPath">Pass builder.Environment.WebRootPath from the Web project's Program.cs
    /// (Infrastructure isn't an ASP.NET Core project itself, so it can't resolve IWebHostEnvironment on its own).</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string webRootPath)
    {
        services.AddSingleton<IFileStorageService>(sp =>
            new LocalFileStorageService(webRootPath, sp.GetRequiredService<ILogger<LocalFileStorageService>>()));

        services.AddScoped<IDatabaseBackupService, SqlServerBackupService>();

        services.AddHostedService<NotificationGenerationJob>();

        return services;
    }
}
