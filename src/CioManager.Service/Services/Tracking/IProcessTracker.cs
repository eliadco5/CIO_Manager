namespace CioManager.Service.Services.Tracking;

public interface IProcessTracker
{
    Task TrackAsync(TrackedProcess process, CancellationToken cancellationToken = default);
    Task UntrackAsync(long serial, CancellationToken cancellationToken = default);
    int GetRunningCount();
    IReadOnlyList<TrackedProcess> GetTrackedProcesses();
    Task<IReadOnlyList<TrackedProcess>> CleanupStaleAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
    bool IsTracked(long serial);
}

