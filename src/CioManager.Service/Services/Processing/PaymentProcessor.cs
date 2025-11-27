using CioManager.Service.Configuration;
using CioManager.Service.Data;
using CioManager.Service.Services.Execution;
using CioManager.Service.Services.Tracking;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Processing;

public class PaymentProcessor : IPaymentProcessor
{
    private readonly IPaymentRepository _repository;
    private readonly IPaymentExecutor _executor;
    private readonly IProcessTracker _processTracker;
    private readonly IRetryTracker _retryTracker;
    private readonly ProcessingSettings _processingSettings;
    private readonly ILogger<PaymentProcessor> _logger;
    private readonly SemaphoreSlim _semaphore;
    
    private DateTime? _lastProcessedAt;
    private int _totalStartedInSession;

    public PaymentProcessor(
        IPaymentRepository repository,
        IPaymentExecutor executor,
        IProcessTracker processTracker,
        IRetryTracker retryTracker,
        IOptions<ProcessingSettings> processingSettings,
        ILogger<PaymentProcessor> logger)
    {
        _repository = repository;
        _executor = executor;
        _processTracker = processTracker;
        _retryTracker = retryTracker;
        _processingSettings = processingSettings.Value;
        _logger = logger;
        _semaphore = new SemaphoreSlim(_processingSettings.MaxConcurrentProcesses);
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // First, check tracked processes and clean up completed ones
            await CheckTrackedProcessesAsync(cancellationToken);
            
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
            
            // Start processes for requests that aren't already being tracked
            foreach (var request in pendingRequests)
            {
                // Skip if already has a running process
                if (_processTracker.IsTracked(request.Serial))
                {
                    _logger.LogDebug("Serial {Serial} already has a running process", request.Serial);
                    continue;
                }
                
                // Check if exceeded max tries - mark in DB and skip
                if (_retryTracker.HasExceededMaxTries(request.Serial, _processingSettings.MaxTriesPerSerial))
                {
                    if (!_retryTracker.IsMarkedInDb(request.Serial))
                    {
                        _logger.LogWarning("Serial {Serial} exceeded max tries ({Max}). Marking as failed in DB (c_result = -100)", 
                            request.Serial, _processingSettings.MaxTriesPerSerial);
                        await _repository.MarkAsExceededMaxTriesAsync(request.Serial, cancellationToken);
                        _retryTracker.MarkAsInDb(request.Serial);
                    }
                    continue;
                }
                
                await StartProcessForRequestAsync(request, cancellationToken);
            }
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

    private async Task StartProcessForRequestAsync(Models.PaymentRequest request, CancellationToken cancellationToken)
    {
        var acquired = await _semaphore.WaitAsync(0, cancellationToken);
        if (!acquired)
        {
            _logger.LogDebug("Could not acquire semaphore for serial {Serial}", request.Serial);
            return;
        }
        
        try
        {
            var tryCount = _retryTracker.GetTryCount(request.Serial) + 1;
            _logger.LogInformation("Starting process for serial {Serial} (attempt {Try}/{Max})", 
                request.Serial, tryCount, _processingSettings.MaxTriesPerSerial);
            
            // Increment try count BEFORE starting
            _retryTracker.IncrementTryCount(request.Serial);
            
            var pid = await _executor.StartProcessAsync(request, cancellationToken);
            
            if (pid.HasValue)
            {
                _lastProcessedAt = DateTime.UtcNow;
                Interlocked.Increment(ref _totalStartedInSession);
                _logger.LogInformation("Process started for serial {Serial} with PID {Pid}", request.Serial, pid.Value);
            }
            else
            {
                _logger.LogWarning("Failed to start process for serial {Serial}", request.Serial);
                _semaphore.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting process for serial {Serial}", request.Serial);
            _semaphore.Release();
        }
    }

    private async Task CheckTrackedProcessesAsync(CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromMinutes(_processingSettings.ProcessTimeoutMinutes);
        var trackedProcesses = _processTracker.GetTrackedProcesses();
        
        foreach (var tracked in trackedProcesses)
        {
            // Check if process completed (DB shows not pending anymore)
            var stillPending = await _repository.IsStillPendingAsync(tracked.Serial, cancellationToken);
            
            if (!stillPending)
            {
                // Process completed successfully (checkinout.exe updated the DB)
                _logger.LogInformation("Serial {Serial} completed successfully (DB updated by checkinout.exe)", tracked.Serial);
                _retryTracker.Reset(tracked.Serial); // Clear retry count on success
                await CleanupTrackedProcessAsync(tracked, cancellationToken);
                continue;
            }
            
            // Check if process exited
            if (tracked.HasExited)
            {
                _logger.LogDebug("Process for serial {Serial} exited but DB still pending - will retry on next cycle", 
                    tracked.Serial);
                await CleanupTrackedProcessAsync(tracked, cancellationToken);
                continue;
            }
            
            // Check for timeout (hung process)
            if (tracked.Elapsed > timeout)
            {
                _logger.LogWarning("Process for serial {Serial} exceeded timeout ({Timeout}). Killing PID {Pid}...", 
                    tracked.Serial, timeout, tracked.ProcessId);
                
                try
                {
                    tracked.Process.Kill(entireProcessTree: true);
                    _logger.LogInformation("Killed hung process PID {Pid} for serial {Serial}", 
                        tracked.ProcessId, tracked.Serial);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to kill process PID {Pid} for serial {Serial}", 
                        tracked.ProcessId, tracked.Serial);
                }
                
                await CleanupTrackedProcessAsync(tracked, cancellationToken);
            }
        }
    }

    private async Task CleanupTrackedProcessAsync(TrackedProcess tracked, CancellationToken cancellationToken)
    {
        await _processTracker.UntrackAsync(tracked.Serial, cancellationToken);
        tracked.Process.Dispose();
        _semaphore.Release();
    }

    public ProcessingStatus GetStatus()
    {
        return new ProcessingStatus
        {
            RunningProcesses = _processTracker.GetRunningCount(),
            MaxProcesses = _processingSettings.MaxConcurrentProcesses,
            LastProcessedAt = _lastProcessedAt,
            TotalStartedInSession = _totalStartedInSession
        };
    }
}
