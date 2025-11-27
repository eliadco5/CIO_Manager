using CioManager.Service.Models;

namespace CioManager.Service.Services.Execution;

/// <summary>
/// Placeholder for future internal payment processing logic.
/// </summary>
public class InternalPaymentExecutor : IPaymentExecutor
{
    private readonly ILogger<InternalPaymentExecutor> _logger;

    public InternalPaymentExecutor(ILogger<InternalPaymentExecutor> logger)
    {
        _logger = logger;
    }

    public bool CanExecute(PaymentRequest request) => false;

    public Task<long?> StartProcessAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Internal payment executor is not yet implemented. Serial: {Serial}", request.Serial);
        throw new NotImplementedException("Internal payment processing is not yet implemented.");
    }
}
