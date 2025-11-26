using CioManager.Service.Configuration;
using CioManager.Service.Data;
using CioManager.Service.Models;
using CioManager.Service.Services.Execution;
using CioManager.Service.Services.Tracking;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Processing;

public class PaymentProcessor : IPaymentProcessor
{
    private readonly IPaymentRepository _repository;
    private readonly IPaymentExecutor _executor;
    private readonly IProcessTracker _processTracker;
    private readonly ProcessingSettings _processingSettings;
    private readonly RetrySettings _retrySettings;
    private readonly ILogger<PaymentProcessor> _logger;
    private readonly SemaphoreSlim _semaphore;
    
    private DateTime? _lastProcessedAt;
    private int _totalProcessedInSession;

    public PaymentProcessor(
        IPaymentRepository repository,
        IPaymentExecutor executor,
        IProcessTracker processTracker,
        IOptions<ProcessingSettings> processingSettings,
        IOptions<RetrySettings> retrySettings,
        ILogger<PaymentProcessor> logger)
    {
        _repository = repository;
        _executor = executor;
        _processTracker = processTracker;
        _processingSettings = processingSettings.Value;
        _retrySettings = retrySettings.Value;
        _logger = logger;
        _semaphore = new SemaphoreSlim(_processingSettings.MaxConcurrentProcesses);
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // First, cleanup any stale processes
            await CleanupStaleProcessesAsync(cancellationToken);
            
            // Calculate available slots
            var availableSlots = _semaphore.CurrentCount;
            
            if (availableSlots <= 0)
            {
                _logger.LogDebug("No available slots. Running: {Running}, Max: {Max}", 
                    _processTracker.GetRunningCount(), _processingSettings.MaxConcurrentProcesses);
                return;
            }
            
            // Fetch pending requests (limited by available slots)
            var pendingRequests = await _repository.GetPendingRequestsAsync(availableSlots, cancellationToken);
            
            if (pendingRequests.Count == 0)
            {
                _logger.LogDebug("No pending requests found");
                return;
            }
            
            _logger.LogInformation("Found {Count} pending requests. Available slots: {Slots}", 
                pendingRequests.Count, availableSlots);
            
            // Process each request
            var tasks = pendingRequests
                .Where(r => !_processTracker.IsTracked(r.Serial))
                .Select(request => ProcessRequestAsync(request, cancellationToken))
                .ToList();
            
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Processing cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during pending requests processing");
        }
    }

    private async Task ProcessRequestAsync(PaymentRequest request, CancellationToken cancellationToken)
    {
        var acquired = await _semaphore.WaitAsync(0, cancellationToken);
        if (!acquired)
        {
            _logger.LogDebug("Could not acquire semaphore for serial {Serial}", request.Serial);
            return;
        }
        
        try
        {
            _logger.LogInformation("Processing serial {Serial}", request.Serial);
            
            // Execute the payment processing
            var result = await _executor.ExecuteAsync(request, cancellationToken);
            
            // Update database based on result
            if (result.Success)
            {
                await _repository.UpdateResultAsync(request.Serial, result.ExitCode, null, cancellationToken);
                _lastProcessedAt = DateTime.UtcNow;
                Interlocked.Increment(ref _totalProcessedInSession);
                
                _logger.LogInformation("Serial {Serial} processed successfully. Duration: {Duration}", 
                    request.Serial, result.Duration);
            }
            else
            {
                await HandleFailedExecutionAsync(request, result, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing serial {Serial}", request.Serial);
            await HandleFailedExecutionAsync(request, 
                ExecutionResult.Failed(request.Serial, ex.Message, TimeSpan.Zero), 
                cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task HandleFailedExecutionAsync(PaymentRequest request, ExecutionResult result, CancellationToken cancellationToken)
    {
        var retryCount = request.RetryCount + 1;
        
        if (retryCount >= _retrySettings.MaxAttempts && _retrySettings.MarkFailedAfterMaxAttempts)
        {
            _logger.LogWarning("Serial {Serial} exceeded max retry attempts ({Max}). Marking as failed.", 
                request.Serial, _retrySettings.MaxAttempts);
            await _repository.MarkAsFailedAsync(request.Serial, result.ErrorMessage, cancellationToken);
        }
        else
        {
            _logger.LogWarning("Serial {Serial} failed (attempt {Attempt}/{Max}). Will retry. Error: {Error}", 
                request.Serial, retryCount, _retrySettings.MaxAttempts, result.ErrorMessage);
            await _repository.IncrementRetryCountAsync(request.Serial, result.ErrorMessage, cancellationToken);
        }
    }

    public async Task CleanupStaleProcessesAsync(CancellationToken cancellationToken = default)
    {
        var timeout = TimeSpan.FromMinutes(_processingSettings.ProcessTimeoutMinutes);
        var staleProcesses = await _processTracker.CleanupStaleAsync(timeout, cancellationToken);
        
        foreach (var stale in staleProcesses)
        {
            _logger.LogWarning("Cleaned up stale process for serial {Serial}. Was running for {Duration}", 
                stale.Serial, stale.Elapsed);
            
            await _repository.IncrementRetryCountAsync(stale.Serial, "Process timed out and was killed", cancellationToken);
        }
    }

    public ProcessingStatus GetStatus()
    {
        return new ProcessingStatus
        {
            RunningProcesses = _processTracker.GetRunningCount(),
            MaxProcesses = _processingSettings.MaxConcurrentProcesses,
            LastProcessedAt = _lastProcessedAt,
            TotalProcessedInSession = _totalProcessedInSession
        };
    }
}

