using CioManager.Service.Models;

namespace CioManager.Service.Data;

public interface IPaymentRepository
{
    Task<IReadOnlyList<PaymentRequest>> GetPendingRequestsAsync(int limit, CancellationToken cancellationToken = default);
    Task UpdateResultAsync(long serial, int result, long? processId, CancellationToken cancellationToken = default);
    Task IncrementRetryCountAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default);
    Task MarkAsFailedAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default);
    Task ClearStaleProcessIdsAsync(CancellationToken cancellationToken = default);
    Task SetProcessIdAsync(long serial, long processId, CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
}

