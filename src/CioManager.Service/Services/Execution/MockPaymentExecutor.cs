using CioManager.Service.Configuration;
using CioManager.Service.Models;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Execution;

public class MockPaymentExecutor : IPaymentExecutor
{
    private readonly ProcessingSettings _settings;
    private readonly ILogger<MockPaymentExecutor> _logger;
    private readonly Random _random = new();

    public MockPaymentExecutor(
        IOptions<ProcessingSettings> settings,
        ILogger<MockPaymentExecutor> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public bool CanExecute(PaymentRequest request)
    {
        return true;
    }

    public async Task<ExecutionResult> ExecuteAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        
        _logger.LogInformation("Mock: Starting execution for serial {Serial}", request.Serial);
        
        // Simulate processing time (1-5 seconds)
        var processingTime = _random.Next(1000, 5000);
        await Task.Delay(processingTime, cancellationToken);
        
        var duration = DateTime.UtcNow - startTime;
        
        // Simulate 80% success rate
        var success = _random.Next(100) < 80;
        
        if (success)
        {
            _logger.LogInformation("Mock: Serial {Serial} completed successfully in {Duration}ms", 
                request.Serial, processingTime);
            return ExecutionResult.Successful(request.Serial, 1, duration);
        }
        else
        {
            var errorMessage = GetRandomError();
            _logger.LogWarning("Mock: Serial {Serial} failed with error: {Error}", 
                request.Serial, errorMessage);
            return ExecutionResult.Failed(request.Serial, errorMessage, duration);
        }
    }

    private string GetRandomError()
    {
        var errors = new[]
        {
            "Connection timeout",
            "Invalid payment data",
            "External service unavailable",
            "Validation failed",
            "Network error"
        };
        return errors[_random.Next(errors.Length)];
    }
}
