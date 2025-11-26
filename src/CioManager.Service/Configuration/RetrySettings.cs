namespace CioManager.Service.Configuration;

public class RetrySettings
{
    public const string SectionName = "Retry";
    
    public int MaxAttempts { get; set; } = 3;
    public int DelayBetweenAttemptsMs { get; set; } = 5000;
    public bool MarkFailedAfterMaxAttempts { get; set; } = true;
}

