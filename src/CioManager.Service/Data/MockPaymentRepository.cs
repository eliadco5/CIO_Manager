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
                ProcessId = null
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

    public Task<bool> IsStillPendingAsync(long serial, CancellationToken cancellationToken = default)
    {
        if (_payments.TryGetValue(serial, out var payment))
        {
            var isPending = payment.Result == 0 || payment.Result == null;
            
            // Simulate checkinout.exe completing the work after some time
            if (isPending && Random.Shared.Next(100) < 30) // 30% chance to complete
            {
                payment.Result = 1;
                _logger.LogDebug("Mock: Serial {Serial} marked as completed by simulated checkinout.exe", serial);
                return Task.FromResult(false);
            }
            
            return Task.FromResult(isPending);
        }
        return Task.FromResult(false);
    }

    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Mock: Connection test - OK");
        return Task.FromResult(true);
    }
}
