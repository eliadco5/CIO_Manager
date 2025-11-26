using System.Data;
using System.Data.Odbc;
using CioManager.Service.Configuration;
using Microsoft.Extensions.Options;

namespace CioManager.Service.Data;

public class SybaseConnectionFactory : IDbConnectionFactory
{
    private readonly DatabaseSettings _settings;
    private readonly ILogger<SybaseConnectionFactory> _logger;

    public SybaseConnectionFactory(
        IOptions<DatabaseSettings> settings,
        ILogger<SybaseConnectionFactory> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<IDbConnection> CreateConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new OdbcConnection(_settings.ConnectionString);
        
        try
        {
            await connection.OpenAsync(cancellationToken);
            _logger.LogDebug("Database connection established");
            return connection;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to establish database connection");
            connection.Dispose();
            throw;
        }
    }
}

