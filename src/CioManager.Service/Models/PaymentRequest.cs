namespace CioManager.Service.Models;

public class PaymentRequest
{
    public long Serial { get; set; }
    public int? Result { get; set; }
    public long? ProcessId { get; set; }
    public int RetryCount { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public string? LastError { get; set; }
}

