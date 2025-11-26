using CioManager.Service.Configuration;
using CioManager.Service.Data;
using CioManager.Service.Services.Processing;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Workers;

public class PaymentWorker : BackgroundService
{
    private readonly IPaymentProcessor _processor;
    private readonly IPaymentRepository _repository;
    private readonly ProcessingSettings _settings;
    private readonly ILogger<PaymentWorker> _logger;

    public PaymentWorker(
        IPaymentProcessor processor,
        IPaymentRepository repository,
        IOptions<ProcessingSettings> settings,
        ILogger<PaymentWorker> logger)
    {
        _processor = processor;
        _repository = repository;
        _settings = settings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Payment Worker starting...");
        
        // Startup cleanup
        if (_settings.StaleProcessCleanupOnStartup)
        {
            _logger.LogInformation("Performing startup cleanup of stale process IDs...");
            try
            {
                await _repository.ClearStaleProcessIdsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean up stale process IDs on startup");
            }
        }
        
        // Verify database connection
        if (!await _repository.TestConnectionAsync(stoppingToken))
        {
            _logger.LogCritical("Cannot connect to database. Worker cannot start.");
            return;
        }
        
        _logger.LogInformation("Payment Worker started. Polling interval: {Interval}s, Max concurrent: {Max}", 
            _settings.PollingIntervalSeconds, _settings.MaxConcurrentProcesses);
        
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_settings.PollingIntervalSeconds));
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _processor.ProcessPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in processing cycle");
            }
            
            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
        
        _logger.LogInformation("Payment Worker stopping...");
        
        // Graceful shutdown - wait for running processes or force kill after timeout
        await HandleGracefulShutdownAsync();
        
        _logger.LogInformation("Payment Worker stopped");
    }

    private async Task HandleGracefulShutdownAsync()
    {
        var status = _processor.GetStatus();
        
        if (status.RunningProcesses == 0)
        {
            _logger.LogInformation("No running processes. Shutdown complete.");
            return;
        }
        
        _logger.LogInformation("Waiting for {Count} running processes to complete...", status.RunningProcesses);
        
        // Wait up to 30 seconds for graceful shutdown
        var shutdownTimeout = TimeSpan.FromSeconds(30);
        var deadline = DateTime.UtcNow + shutdownTimeout;
        
        while (DateTime.UtcNow < deadline)
        {
            status = _processor.GetStatus();
            if (status.RunningProcesses == 0)
            {
                _logger.LogInformation("All processes completed gracefully");
                return;
            }
            
            await Task.Delay(1000);
        }
        
        _logger.LogWarning("Shutdown timeout reached. {Count} processes may be terminated.", status.RunningProcesses);
    }
}

