namespace CioManager.Service.Services.Processing;

public interface IPaymentProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
    ProcessingStatus GetStatus();
}

public class ProcessingStatus
{
    public int RunningProcesses { get; set; }
    public int MaxProcesses { get; set; }
    public int AvailableSlots => MaxProcesses - RunningProcesses;
    public DateTime? LastProcessedAt { get; set; }
    public int TotalStartedInSession { get; set; }
}
