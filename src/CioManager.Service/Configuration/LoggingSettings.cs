namespace CioManager.Service.Configuration;

public class LoggingSettings
{
    public const string SectionName = "Logging";
    
    public string Directory { get; set; } = "logs";
    public string FileNamePattern { get; set; } = "cio_manager_.log";
    public int RetainDays { get; set; } = 30;
    public string MinimumLevel { get; set; } = "Information";
}

