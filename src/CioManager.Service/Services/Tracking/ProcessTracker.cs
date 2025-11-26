using System.Collections.Concurrent;

namespace CioManager.Service.Services.Tracking;

public class ProcessTracker : IProcessTracker
{
    private readonly ConcurrentDictionary<long, TrackedProcess> _processes = new();
    private readonly ILogger<ProcessTracker> _logger;

    public ProcessTracker(ILogger<ProcessTracker> logger)
    {
        _logger = logger;
    }

    public Task TrackAsync(TrackedProcess process, CancellationToken cancellationToken = default)
    {
        if (_processes.TryAdd(process.Serial, process))
        {
            _logger.LogDebug("Tracking process for serial {Serial}, PID: {Pid}", 
                process.Serial, process.Process.Id);
        }
        else
        {
            _logger.LogWarning("Process for serial {Serial} is already being tracked", process.Serial);
        }
        
        return Task.CompletedTask;
    }

    public Task UntrackAsync(long serial, CancellationToken cancellationToken = default)
    {
        if (_processes.TryRemove(serial, out var removed))
        {
            _logger.LogDebug("Untracked process for serial {Serial}", serial);
        }
        
        return Task.CompletedTask;
    }

    public int GetRunningCount()
    {
        // Clean up exited processes and return count of still running
        var running = 0;
        foreach (var kvp in _processes)
        {
            if (!kvp.Value.HasExited)
            {
                running++;
            }
        }
        return running;
    }

    public IReadOnlyList<TrackedProcess> GetTrackedProcesses()
    {
        return _processes.Values.ToList();
    }

    public Task<IReadOnlyList<TrackedProcess>> CleanupStaleAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var staleProcesses = new List<TrackedProcess>();
        
        foreach (var kvp in _processes)
        {
            var process = kvp.Value;
            
            // Check if process has exited
            if (process.HasExited)
            {
                if (_processes.TryRemove(kvp.Key, out _))
                {
                    _logger.LogDebug("Removed exited process for serial {Serial}", kvp.Key);
                }
                continue;
            }
            
            // Check if process has exceeded timeout
            if (process.Elapsed > timeout)
            {
                _logger.LogWarning("Process for serial {Serial} exceeded timeout ({Timeout}). Killing...", 
                    kvp.Key, timeout);
                
                try
                {
                    process.Process.Kill(entireProcessTree: true);
                    staleProcesses.Add(process);
                    
                    if (_processes.TryRemove(kvp.Key, out _))
                    {
                        _logger.LogInformation("Killed and removed stale process for serial {Serial}", kvp.Key);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to kill stale process for serial {Serial}", kvp.Key);
                }
            }
        }
        
        return Task.FromResult<IReadOnlyList<TrackedProcess>>(staleProcesses);
    }

    public bool IsTracked(long serial)
    {
        return _processes.ContainsKey(serial);
    }
}

