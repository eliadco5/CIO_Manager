using CioManager.Service.Models;

namespace CioManager.Service.Services.Execution;

public interface IPaymentExecutor
{
    Task<long?> StartProcessAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    bool CanExecute(PaymentRequest request);
}
