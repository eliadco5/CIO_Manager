using System.Collections.Concurrent;

namespace CioManager.Service.Services.Tracking;

public interface IRetryTracker
{
    int GetTryCount(long serial);
    void IncrementTryCount(long serial);
    bool HasExceededMaxTries(long serial, int maxTries);
    bool IsMarkedInDb(long serial);
    void MarkAsInDb(long serial);
    void Reset(long serial);
    void ResetAll();
}

public class RetryTracker : IRetryTracker
{
    private readonly ConcurrentDictionary<long, RetryInfo> _retryInfo = new();
    private readonly ILogger<RetryTracker> _logger;

    public RetryTracker(ILogger<RetryTracker> logger)
    {
        _logger = logger;
    }

    public int GetTryCount(long serial)
    {
        return _retryInfo.TryGetValue(serial, out var info) ? info.TryCount : 0;
    }

    public void IncrementTryCount(long serial)
    {
        _retryInfo.AddOrUpdate(
            serial,
            _ => new RetryInfo { TryCount = 1, LastAttempt = DateTime.UtcNow },
            (_, existing) =>
            {
                existing.TryCount++;
                existing.LastAttempt = DateTime.UtcNow;
                return existing;
            });
        
        var count = GetTryCount(serial);
        _logger.LogDebug("Serial {Serial} try count: {Count}", serial, count);
    }

    public bool HasExceededMaxTries(long serial, int maxTries)
    {
        var count = GetTryCount(serial);
        return count >= maxTries;
    }

    public bool IsMarkedInDb(long serial)
    {
        return _retryInfo.TryGetValue(serial, out var info) && info.MarkedInDb;
    }

    public void MarkAsInDb(long serial)
    {
        _retryInfo.AddOrUpdate(
            serial,
            _ => new RetryInfo { MarkedInDb = true },
            (_, existing) =>
            {
                existing.MarkedInDb = true;
                return existing;
            });
        _logger.LogDebug("Serial {Serial} marked as updated in DB", serial);
    }

    public void Reset(long serial)
    {
        if (_retryInfo.TryRemove(serial, out _))
        {
            _logger.LogDebug("Reset retry count for serial {Serial}", serial);
        }
    }

    public void ResetAll()
    {
        var count = _retryInfo.Count;
        _retryInfo.Clear();
        _logger.LogInformation("Reset all retry counters ({Count} entries)", count);
    }

    private class RetryInfo
    {
        public int TryCount { get; set; }
        public DateTime LastAttempt { get; set; }
        public bool MarkedInDb { get; set; }
    }
}
