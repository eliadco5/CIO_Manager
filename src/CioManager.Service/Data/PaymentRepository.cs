using System.Data;
using System.Data.Odbc;
using CioManager.Service.Configuration;
using CioManager.Service.Models;
using Dapper;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;

namespace CioManager.Service.Data;

public class PaymentRepository : IPaymentRepository
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly DatabaseSettings _dbSettings;
    private readonly ILogger<PaymentRepository> _logger;
    private readonly ResiliencePipeline _resiliencePipeline;

    public PaymentRepository(
        IDbConnectionFactory connectionFactory,
        IOptions<DatabaseSettings> dbSettings,
        ILogger<PaymentRepository> logger)
    {
        _connectionFactory = connectionFactory;
        _dbSettings = dbSettings.Value;
        _logger = logger;
        
        _resiliencePipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = _dbSettings.RetryCount,
                Delay = TimeSpan.FromMilliseconds(_dbSettings.RetryDelayMs),
                BackoffType = DelayBackoffType.Exponential,
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        args.Outcome.Exception,
                        "Database operation failed. Retry attempt {Attempt} of {MaxAttempts}",
                        args.AttemptNumber,
                        _dbSettings.RetryCount);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    public async Task<IReadOnlyList<PaymentRequest>> GetPendingRequestsAsync(int limit, CancellationToken cancellationToken = default)
    {
        return await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            // Include c_result = -1 (timeout from caller) as pending
            var sql = $@"SELECT TOP {limit}
                    c_serial AS Serial,
                    c_result AS Result,
                    c_process_id AS ProcessId
                FROM checkinout_payments
                WHERE (c_result = 0 OR c_result IS NULL OR c_result = -1)
                ORDER BY c_serial";
            
            var results = await connection.QueryAsync<PaymentRequest>(
                new CommandDefinition(sql, commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            return results.ToList();
        }, cancellationToken);
    }

    public async Task<bool> IsStillPendingAsync(long serial, CancellationToken cancellationToken = default)
    {
        return await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            // Include c_result = -1 (timeout from caller) as pending
            var sql = $@"SELECT COUNT(*) FROM checkinout_payments 
                WHERE c_serial = {serial} AND (c_result = 0 OR c_result IS NULL OR c_result = -1)";
            
            var count = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(sql, commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            return count > 0;
        }, cancellationToken);
    }

    public async Task MarkAsExceededMaxTriesAsync(long serial, CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            // Use raw ODBC command for parameter binding
            using var cmd = ((OdbcConnection)connection).CreateCommand();
            cmd.CommandText = "UPDATE checkinout_payments SET c_result = -100 WHERE c_serial = ?";
            cmd.CommandTimeout = _dbSettings.CommandTimeoutSeconds;
            cmd.Parameters.AddWithValue("@p1", serial);
            
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            
            _logger.LogWarning("Marked serial {Serial} as exceeded max tries (c_result = -100)", serial);
        }, cancellationToken);
    }

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            await connection.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT 1", commandTimeout: 5, cancellationToken: cancellationToken));
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database connection test failed");
            return false;
        }
    }
}
