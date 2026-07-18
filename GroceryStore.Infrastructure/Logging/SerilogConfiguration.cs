using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;

namespace GroceryStore.Infrastructure.Logging;

public static class SerilogConfiguration
{
    /// <summary>
    /// Call from Program.cs BEFORE building the host:
    ///   builder.Host.UseSerilog((ctx, cfg) => SerilogConfiguration.Configure(cfg, ctx.Configuration));
    /// Logs to console (dev-friendly) and a rolling daily file. (Previously also wrote to a SQL
    /// Server table, but that required a SQL Server connection string; since the app now runs on
    /// SQLite the file log is the durable trail — open Logs/grocerystore-*.log for the audit trail.)
    /// </summary>
    public static void Configure(LoggerConfiguration loggerConfig, IConfiguration configuration)
    {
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
    }
}
