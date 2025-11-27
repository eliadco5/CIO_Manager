using CioManager.Service.Models;

namespace CioManager.Service.Data;

public interface IPaymentRepository
{
    Task<IReadOnlyList<PaymentRequest>> GetPendingRequestsAsync(int limit, CancellationToken cancellationToken = default);
    Task<bool> IsStillPendingAsync(long serial, CancellationToken cancellationToken = default);
    Task MarkAsExceededMaxTriesAsync(long serial, CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
}
