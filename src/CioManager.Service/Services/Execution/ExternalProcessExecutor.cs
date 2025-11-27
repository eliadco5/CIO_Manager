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

    public async Task<long?> StartProcessAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (!CanExecute(request))
        {
            return null;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _settings.ExecutablePath,
                Arguments = request.Serial.ToString(),
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = new Process { StartInfo = startInfo };
            
            _logger.LogInformation("Starting process for serial {Serial}: {Path} {Args}", 
                request.Serial, startInfo.FileName, startInfo.Arguments);

            if (!process.Start())
            {
                _logger.LogError("Failed to start process for serial {Serial}", request.Serial);
                return null;
            }

            // Track the process for monitoring
            var trackedProcess = new TrackedProcess
            {
                Serial = request.Serial,
                Process = process,
                StartedAt = DateTime.UtcNow
            };
            
            await _processTracker.TrackAsync(trackedProcess, cancellationToken);
            
            _logger.LogInformation("Process started with PID {Pid} for serial {Serial}", 
                process.Id, request.Serial);

            return process.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting process for serial {Serial}", request.Serial);
            return null;
        }
    }
}
