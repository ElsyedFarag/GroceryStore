using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;

namespace GroceryStore.Infrastructure.Logging;

public static class SerilogConfiguration
{
    /// <summary>
    /// Call from Program.cs BEFORE building the host:
    ///   builder.Host.UseSerilog((ctx, cfg) => SerilogConfiguration.Configure(cfg, ctx.Configuration));
    /// Logs to console (dev-friendly), a rolling daily file, and a SQL Server table (for querying
    /// errors/audit trail from within the app itself later, e.g. an admin "activity log" screen).
    /// </summary>
    public static void Configure(LoggerConfiguration loggerConfig, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        loggerConfig
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .WriteTo.Console(outputTemplate:
                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
            .WriteTo.File(
                path: "Logs/grocerystore-.log",
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}");

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            loggerConfig.WriteTo.MSSqlServer(
                connectionString: connectionString,
                sinkOptions: new Serilog.Sinks.MSSqlServer.MSSqlServerSinkOptions
                {
                    TableName = "ApplicationLogs",
                    AutoCreateSqlTable = true
                },
                restrictedToMinimumLevel: LogEventLevel.Warning); // avoid flooding the DB with Info-level noise
        }
    }
}
