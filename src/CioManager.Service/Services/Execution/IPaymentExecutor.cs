using CioManager.Service.Models;

namespace CioManager.Service.Services.Execution;

public interface IPaymentExecutor
{
    Task<ExecutionResult> ExecuteAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    bool CanExecute(PaymentRequest request);
}

