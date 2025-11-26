using CioManager.Service.Configuration;
using CioManager.Service.Data;
using CioManager.Service.Health;
using CioManager.Service.Services.Execution;
using CioManager.Service.Services.Processing;
using CioManager.Service.Services.Tracking;
using CioManager.Service.Workers;

namespace CioManager.Service.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCioManagerServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration
        services.Configure<DatabaseSettings>(configuration.GetSection(DatabaseSettings.SectionName));
        services.Configure<ProcessingSettings>(configuration.GetSection(ProcessingSettings.SectionName));
        services.Configure<RetrySettings>(configuration.GetSection(RetrySettings.SectionName));
        services.Configure<HealthCheckSettings>(configuration.GetSection(HealthCheckSettings.SectionName));
        services.Configure<LoggingSettings>(configuration.GetSection(LoggingSettings.SectionName));
        
        var processingSettings = configuration.GetSection(ProcessingSettings.SectionName).Get<ProcessingSettings>() 
            ?? new ProcessingSettings();
        
        // Data layer - choose implementation based on UseMocks
        if (processingSettings.UseMocks)
        {
            services.AddSingleton<IPaymentRepository, MockPaymentRepository>();
        }
        else
        {
            services.AddSingleton<IDbConnectionFactory, SybaseConnectionFactory>();
            services.AddSingleton<IPaymentRepository, PaymentRepository>();
        }
        
        // Services
        services.AddSingleton<IProcessTracker, ProcessTracker>();
        services.AddSingleton<IPaymentProcessor, PaymentProcessor>();
        
        // Executor - based on configuration
        if (processingSettings.ExecutionMode == ExecutionMode.MockSlow)
        {
            services.AddSingleton<IPaymentExecutor, MockSlowExecutor>();
        }
        else if (processingSettings.UseMocks || processingSettings.ExecutionMode == ExecutionMode.Mock)
        {
            services.AddSingleton<IPaymentExecutor, MockPaymentExecutor>();
        }
        else if (processingSettings.ExecutionMode == ExecutionMode.Internal)
        {
            services.AddSingleton<IPaymentExecutor, InternalPaymentExecutor>();
        }
        else
        {
            services.AddSingleton<IPaymentExecutor, ExternalProcessExecutor>();
        }
        
        // Worker
        services.AddHostedService<PaymentWorker>();
        
        return services;
    }
    
    public static IServiceCollection AddCioManagerHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" })
            .AddCheck<ProcessingHealthCheck>("processing", tags: new[] { "live" });
        
        return services;
    }
}
