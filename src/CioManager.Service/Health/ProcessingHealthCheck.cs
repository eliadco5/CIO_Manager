using CioManager.Service.Services.Processing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CioManager.Service.Health;

public class ProcessingHealthCheck : IHealthCheck
{
    private readonly IPaymentProcessor _processor;
    private readonly ILogger<ProcessingHealthCheck> _logger;

    public ProcessingHealthCheck(
        IPaymentProcessor processor,
        ILogger<ProcessingHealthCheck> logger)
    {
        _processor = processor;
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var status = _processor.GetStatus();
            
            var data = new Dictionary<string, object>
            {
                ["runningProcesses"] = status.RunningProcesses,
                ["maxProcesses"] = status.MaxProcesses,
                ["availableSlots"] = status.AvailableSlots,
                ["totalProcessedInSession"] = status.TotalProcessedInSession
            };
            
            if (status.LastProcessedAt.HasValue)
            {
                data["lastProcessedAt"] = status.LastProcessedAt.Value.ToString("O");
            }
            
            return Task.FromResult(HealthCheckResult.Healthy("Processing service is healthy", data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Processing health check failed");
            return Task.FromResult(HealthCheckResult.Unhealthy("Processing health check failed", ex));
        }
    }
}

