using System.Diagnostics;
using CioManager.Service.Configuration;
using CioManager.Service.Models;
using CioManager.Service.Services.Tracking;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Execution;

public class ExternalProcessExecutor : IPaymentExecutor
{
    private readonly ProcessingSettings _settings;
    private readonly IProcessTracker _processTracker;
    private readonly ILogger<ExternalProcessExecutor> _logger;

    public ExternalProcessExecutor(
        IOptions<ProcessingSettings> settings,
        IProcessTracker processTracker,
        ILogger<ExternalProcessExecutor> logger)
    {
        _settings = settings.Value;
        _processTracker = processTracker;
        _logger = logger;
    }

    public bool CanExecute(PaymentRequest request)
    {
        if (string.IsNullOrWhiteSpace(_settings.ExecutablePath))
        {
            _logger.LogError("Executable path is not configured");
            return false;
        }

        if (!File.Exists(_settings.ExecutablePath))
        {
            _logger.LogError("Executable not found: {Path}", _settings.ExecutablePath);
            return false;
        }

        return true;
    }

    public async Task<ExecutionResult> ExecuteAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        
        if (!CanExecute(request))
        {
            return ExecutionResult.Failed(request.Serial, "Executor cannot execute request", TimeSpan.Zero);
        }

        Process? process = null;
        
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _settings.ExecutablePath,
                Arguments = request.Serial.ToString(),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            process = new Process { StartInfo = startInfo };
            
            _logger.LogInformation("Starting process for serial {Serial}: {Path} {Args}", 
                request.Serial, startInfo.FileName, startInfo.Arguments);

            if (!process.Start())
            {
                return ExecutionResult.Failed(request.Serial, "Failed to start process", DateTime.UtcNow - startTime);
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
            
            _logger.LogDebug("Process started with PID {Pid} for serial {Serial}", process.Id, request.Serial);

            // Wait for exit with timeout
            var timeout = TimeSpan.FromMinutes(_settings.ProcessTimeoutMinutes);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
                var duration = DateTime.UtcNow - startTime;

                if (process.ExitCode == 0)
                {
                    _logger.LogInformation("Process completed successfully for serial {Serial}. Duration: {Duration}", 
                        request.Serial, duration);
                    return ExecutionResult.Successful(request.Serial, process.ExitCode, duration);
                }
                else
                {
                    var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
                    _logger.LogWarning("Process exited with code {ExitCode} for serial {Serial}. Error: {Error}", 
                        process.ExitCode, request.Serial, stderr);
                    return ExecutionResult.Failed(request.Serial, $"Exit code: {process.ExitCode}. {stderr}", duration);
                }
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Process timed out for serial {Serial} after {Timeout}", request.Serial, timeout);
                
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to kill timed out process for serial {Serial}", request.Serial);
                }

                return ExecutionResult.Failed(request.Serial, $"Process timed out after {timeout}", DateTime.UtcNow - startTime);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing process for serial {Serial}", request.Serial);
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

