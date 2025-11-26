namespace CioManager.Service.Configuration;

public class HealthCheckSettings
{
    public const string SectionName = "HealthCheck";
    
    public bool Enabled { get; set; } = true;
    public int Port { get; set; } = 5050;
    public string Endpoint { get; set; } = "/health";
}

