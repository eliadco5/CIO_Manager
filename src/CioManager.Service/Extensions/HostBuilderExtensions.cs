using CioManager.Service.Configuration;
using Serilog;
using Serilog.Events;

namespace CioManager.Service.Extensions;

public static class HostBuilderExtensions
{
    public static IHostBuilder UseCioManagerSerilog(this IHostBuilder hostBuilder)
    {
        return hostBuilder.UseSerilog((context, services, configuration) =>
        {
            var loggingSettings = context.Configuration
                .GetSection(LoggingSettings.SectionName)
                .Get<LoggingSettings>() ?? new LoggingSettings();
            
            var logPath = Path.Combine(
                AppContext.BaseDirectory,
                loggingSettings.Directory,
                loggingSettings.FileNamePattern);
            
            var minimumLevel = Enum.TryParse<LogEventLevel>(loggingSettings.MinimumLevel, true, out var level)
                ? level
                : LogEventLevel.Information;
            
            configuration
                .MinimumLevel.Is(minimumLevel)
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithThreadId()
                .WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
                .WriteTo.File(
                    logPath,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: loggingSettings.RetainDays,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
        });
    }
}

