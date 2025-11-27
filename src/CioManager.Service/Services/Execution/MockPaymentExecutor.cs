using CioManager.Service.Configuration;
using CioManager.Service.Models;
using CioManager.Service.Services.Tracking;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Services.Execution;

public class MockPaymentExecutor : IPaymentExecutor
{
    private readonly IProcessTracker _processTracker;
    private readonly ILogger<MockPaymentExecutor> _logger;
    private static long _mockPidCounter = 10000;

    public MockPaymentExecutor(
        IProcessTracker processTracker,
        ILogger<MockPaymentExecutor> logger)
    {
        _processTracker = processTracker;
        _logger = logger;
    }

    public bool CanExecute(PaymentRequest request) => true;

    public Task<long?> StartProcessAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        var mockPid = Interlocked.Increment(ref _mockPidCounter);
        
        _logger.LogInformation("Mock: Started process for serial {Serial} with mock PID {Pid}", 
            request.Serial, mockPid);
        
        return Task.FromResult<long?>(mockPid);
    }
}
