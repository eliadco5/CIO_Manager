using System.Diagnostics;

namespace CioManager.Service.Services.Tracking;

public class TrackedProcess
{
    public long Serial { get; init; }
    public Process Process { get; init; } = null!;
    public DateTime StartedAt { get; init; }
    public int RetryCount { get; init; }
    
    public TimeSpan Elapsed => DateTime.UtcNow - StartedAt;
    
    public bool HasExited => Process?.HasExited ?? true;
    
    public int? ExitCode => HasExited ? Process?.ExitCode : null;
}

