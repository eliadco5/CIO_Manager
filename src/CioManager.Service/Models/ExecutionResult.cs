namespace CioManager.Service.Models;

public class ExecutionResult
{
    public long Serial { get; set; }
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public string? ErrorMessage { get; set; }
    public TimeSpan Duration { get; set; }
    
    public static ExecutionResult Successful(long serial, int exitCode, TimeSpan duration) => new()
    {
        Serial = serial,
        Success = true,
        ExitCode = exitCode,
        Duration = duration
    };
    
    public static ExecutionResult Failed(long serial, string error, TimeSpan duration) => new()
    {
        Serial = serial,
        Success = false,
        ExitCode = -1,
        ErrorMessage = error,
        Duration = duration
    };
}

