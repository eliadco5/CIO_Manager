namespace CioManager.Service.Configuration;

public class ProcessingSettings
{
    public const string SectionName = "Processing";
    
    public int MaxConcurrentProcesses { get; set; } = 3;
    public int PollingIntervalSeconds { get; set; } = 5;
    public int ProcessTimeoutMinutes { get; set; } = 30;
    public bool StaleProcessCleanupOnStartup { get; set; } = true;
    public string ExecutablePath { get; set; } = string.Empty;
    public ExecutionMode ExecutionMode { get; set; } = ExecutionMode.External;
    public bool UseMocks { get; set; } = false;
}

public enum ExecutionMode
{
    External,
    Internal,
    Mock,
    MockSlow
}

