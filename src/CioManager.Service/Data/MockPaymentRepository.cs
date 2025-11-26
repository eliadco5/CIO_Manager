using System.Collections.Concurrent;
using CioManager.Service.Models;

namespace CioManager.Service.Data;

public class MockPaymentRepository : IPaymentRepository
{
    private readonly ConcurrentDictionary<long, PaymentRequest> _payments = new();
    private readonly ILogger<MockPaymentRepository> _logger;
    private long _serialCounter = 1000;

    public MockPaymentRepository(ILogger<MockPaymentRepository> logger)
    {
        _logger = logger;
        
        // Seed with test data
        SeedTestData();
    }

    private void SeedTestData()
    {
        for (int i = 0; i < 10; i++)
        {
            var serial = Interlocked.Increment(ref _serialCounter);
            _payments[serial] = new PaymentRequest
            {
                Serial = serial,
                Result = 0,
                ProcessId = null,
                RetryCount = 0
            };
        }
        _logger.LogInformation("Mock repository seeded with {Count} test payment requests", _payments.Count);
    }

    public Task<IReadOnlyList<PaymentRequest>> GetPendingRequestsAsync(int limit, CancellationToken cancellationToken = default)
    {
        var pending = _payments.Values
            .Where(p => p.Result == 0 || p.Result == null)
            .OrderBy(p => p.Serial)
            .Take(limit)
            .ToList();
        
        _logger.LogDebug("Mock: Found {Count} pending requests (limit: {Limit})", pending.Count, limit);
        return Task.FromResult<IReadOnlyList<PaymentRequest>>(pending);
    }

    public Task UpdateResultAsync(long serial, int result, long? processId, CancellationToken cancellationToken = default)
    {
        if (_payments.TryGetValue(serial, out var payment))
        {
            payment.Result = result;
            payment.ProcessId = processId;
            _logger.LogDebug("Mock: Updated serial {Serial} with result {Result}", serial, result);
        }
        return Task.CompletedTask;
    }

    public Task IncrementRetryCountAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default)
    {
        if (_payments.TryGetValue(serial, out var payment))
        {
            payment.RetryCount++;
            payment.Result = 0;
            payment.ProcessId = null;
            payment.LastError = errorMessage;
            _logger.LogDebug("Mock: Incremented retry for serial {Serial}, count: {Count}", serial, payment.RetryCount);
        }
        return Task.CompletedTask;
    }

    public Task MarkAsFailedAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default)
    {
        if (_payments.TryGetValue(serial, out var payment))
        {
            payment.Result = -1;
            payment.ProcessId = null;
            payment.LastError = errorMessage;
            _logger.LogWarning("Mock: Marked serial {Serial} as failed", serial);
        }
        return Task.CompletedTask;
    }

    public Task ClearStaleProcessIdsAsync(CancellationToken cancellationToken = default)
    {
        var cleared = 0;
        foreach (var payment in _payments.Values.Where(p => p.ProcessId != null && (p.Result == 0 || p.Result == null)))
        {
            payment.ProcessId = null;
            cleared++;
        }
        
        if (cleared > 0)
            _logger.LogInformation("Mock: Cleared {Count} stale process IDs", cleared);
        
        return Task.CompletedTask;
    }

    public Task SetProcessIdAsync(long serial, long processId, CancellationToken cancellationToken = default)
    {
        if (_payments.TryGetValue(serial, out var payment))
        {
            payment.ProcessId = processId;
            _logger.LogDebug("Mock: Set process ID {ProcessId} for serial {Serial}", processId, serial);
        }
        return Task.CompletedTask;
    }

    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Mock: Connection test - OK");
        return Task.FromResult(true);
    }

    // Helper to add more test data dynamically
    public void AddPendingRequest()
    {
        var serial = Interlocked.Increment(ref _serialCounter);
        _payments[serial] = new PaymentRequest
        {
            Serial = serial,
            Result = 0,
            ProcessId = null,
            RetryCount = 0
        };
        _logger.LogInformation("Mock: Added new pending request with serial {Serial}", serial);
    }
}
