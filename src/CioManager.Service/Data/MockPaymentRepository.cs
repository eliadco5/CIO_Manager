using CioManager.Service.Models;

namespace CioManager.Service.Data;

public class MockPaymentRepository : IPaymentRepository
{
    private readonly ILogger<MockPaymentRepository> _logger;
    private readonly Dictionary<long, PaymentRequest> _mockData = new();
    private long _nextSerial = 1001;

    public MockPaymentRepository(ILogger<MockPaymentRepository> logger)
    {
        _logger = logger;
        SeedData();
    }

    private void SeedData()
    {
        // Seed with test data - mix of pending states
        for (int i = 0; i < 5; i++)
        {
            var serial = _nextSerial++;
            _mockData[serial] = new PaymentRequest
            {
                Serial = serial,
                Result = 0, // Pending
                ProcessId = null
            };
        }
        
        // Add some with -1 (timeout from caller - should be retried)
        for (int i = 0; i < 2; i++)
        {
            var serial = _nextSerial++;
            _mockData[serial] = new PaymentRequest
            {
                Serial = serial,
                Result = -1, // Timeout from caller
                ProcessId = null
            };
        }
        
        _logger.LogInformation("Mock repository seeded with {Count} payment requests", _mockData.Count);
    }

    public Task<IReadOnlyList<PaymentRequest>> GetPendingRequestsAsync(int limit, CancellationToken cancellationToken = default)
    {
        // Include c_result = -1 (timeout from caller) as pending
        var pending = _mockData.Values
            .Where(r => r.Result == 0 || r.Result == null || r.Result == -1)
            .OrderBy(r => r.Serial)
            .Take(limit)
            .ToList();
        
        _logger.LogDebug("Mock: Found {Count} pending requests", pending.Count);
        return Task.FromResult<IReadOnlyList<PaymentRequest>>(pending);
    }

    public Task<bool> IsStillPendingAsync(long serial, CancellationToken cancellationToken = default)
    {
        // Include c_result = -1 (timeout from caller) as pending
        var isPending = _mockData.TryGetValue(serial, out var request) && 
                        (request.Result == 0 || request.Result == null || request.Result == -1);
        
        _logger.LogDebug("Mock: Serial {Serial} is still pending: {IsPending}", serial, isPending);
        return Task.FromResult(isPending);
    }

    public Task MarkAsExceededMaxTriesAsync(long serial, CancellationToken cancellationToken = default)
    {
        if (_mockData.TryGetValue(serial, out var request))
        {
            request.Result = -100;
            _logger.LogWarning("Mock: Marked serial {Serial} as exceeded max tries (c_result = -100)", serial);
        }
        return Task.CompletedTask;
    }

    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Mock: Connection test OK");
        return Task.FromResult(true);
    }

    // Helper for testing - simulate checkinout.exe completing a request
    public void SimulateCompletion(long serial, int result = 1)
    {
        if (_mockData.TryGetValue(serial, out var request))
        {
            request.Result = result;
            _logger.LogInformation("Mock: Simulated completion for serial {Serial} with result {Result}", serial, result);
        }
    }
}
