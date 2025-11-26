using System.Diagnostics;
using CioManager.Service.Configuration;
using CioManager.Service.Models;
using CioManager.Service.Services.Tracking;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Execution;

/// <summary>
/// Mock executor that spawns a real process (ping) to test process tracking and killing.
/// </summary>
public class MockSlowExecutor : IPaymentExecutor
{
    private readonly ProcessingSettings _settings;
    private readonly IProcessTracker _processTracker;
    private readonly ILogger<MockSlowExecutor> _logger;

    public MockSlowExecutor(
        IOptions<ProcessingSettings> settings,
        IProcessTracker processTracker,
        ILogger<MockSlowExecutor> logger)
    {
        _settings = settings.Value;
        _processTracker = processTracker;
        _logger = logger;
    }

    public bool CanExecute(PaymentRequest request) => true;

    public async Task<ExecutionResult> ExecuteAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        Process? process = null;

        try
        {
            // Spawn a real process - ping localhost with long timeout (will be killed)
            var startInfo = new ProcessStartInfo
            {
                FileName = "ping",
                Arguments = OperatingSystem.IsWindows() 
                    ? "-n 60 127.0.0.1"  // Windows: 60 pings
                    : "-c 60 127.0.0.1", // Linux: 60 pings
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            process = new Process { StartInfo = startInfo };
            
            _logger.LogInformation("MockSlow: Starting ping process for serial {Serial}", request.Serial);

            if (!process.Start())
            {
                return ExecutionResult.Failed(request.Serial, "Failed to start process", TimeSpan.Zero);
            }

            // Track the process
            var trackedProcess = new TrackedProcess
            {
                Serial = request.Serial,
                Process = process,
                StartedAt = DateTime.UtcNow,
                RetryCount = request.RetryCount
            };

            await _processTracker.TrackAsync(trackedProcess, cancellationToken);
            
            _logger.LogInformation("MockSlow: Process PID {Pid} started for serial {Serial}", 
                process.Id, request.Serial);

            // Wait for exit with short timeout (to test killing)
            var timeout = TimeSpan.FromSeconds(5); // Short timeout to test kill
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
                var duration = DateTime.UtcNow - startTime;

                _logger.LogInformation("MockSlow: Process exited normally for serial {Serial}", request.Serial);
                return ExecutionResult.Successful(request.Serial, process.ExitCode, duration);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("MockSlow: Process timed out for serial {Serial}. Killing PID {Pid}...", 
                    request.Serial, process.Id);

                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        _logger.LogInformation("MockSlow: Successfully killed PID {Pid} for serial {Serial}", 
                            process.Id, request.Serial);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "MockSlow: Failed to kill process PID {Pid}", process.Id);
                }

                return ExecutionResult.Failed(request.Serial, "Process timed out and was killed", DateTime.UtcNow - startTime);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MockSlow: Error for serial {Serial}", request.Serial);
            return ExecutionResult.Failed(request.Serial, ex.Message, DateTime.UtcNow - startTime);
        }
        finally
        {
            if (process != null)
            {
                await _processTracker.UntrackAsync(request.Serial, cancellationToken);
                process.Dispose();
            }
        }
    }
}

