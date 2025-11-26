using CioManager.Service.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CioManager.Service.Health;

public class DatabaseHealthCheck : IHealthCheck
{
    private readonly IPaymentRepository _repository;
    private readonly ILogger<DatabaseHealthCheck> _logger;

    public DatabaseHealthCheck(
        IPaymentRepository repository,
        ILogger<DatabaseHealthCheck> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var isHealthy = await _repository.TestConnectionAsync(cancellationToken);
            
            if (isHealthy)
            {
                return HealthCheckResult.Healthy("Database connection is healthy");
            }
            
            return HealthCheckResult.Unhealthy("Database connection failed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check failed");
            return HealthCheckResult.Unhealthy("Database health check failed", ex);
        }
    }
}

