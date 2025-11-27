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

    public async Task<long?> StartProcessAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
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
                CreateNoWindow = true
            };

            var process = new Process { StartInfo = startInfo };
            
            _logger.LogInformation("MockSlow: Starting ping process for serial {Serial}", request.Serial);

            if (!process.Start())
            {
                return null;
            }

            // Track the process
            var trackedProcess = new TrackedProcess
            {
                Serial = request.Serial,
                Process = process,
                StartedAt = DateTime.UtcNow
            };

            await _processTracker.TrackAsync(trackedProcess, cancellationToken);
            
            _logger.LogInformation("MockSlow: Process PID {Pid} started for serial {Serial}", 
                process.Id, request.Serial);

            return process.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MockSlow: Error for serial {Serial}", request.Serial);
            return null;
        }
    }
}
