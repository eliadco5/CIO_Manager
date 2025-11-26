using System.Data;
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
    private readonly RetrySettings _retrySettings;
    private readonly ILogger<PaymentRepository> _logger;
    private readonly ResiliencePipeline _resiliencePipeline;

    public PaymentRepository(
        IDbConnectionFactory connectionFactory,
        IOptions<DatabaseSettings> dbSettings,
        IOptions<RetrySettings> retrySettings,
        ILogger<PaymentRepository> logger)
    {
        _connectionFactory = connectionFactory;
        _dbSettings = dbSettings.Value;
        _retrySettings = retrySettings.Value;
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
            
            const string sql = """
                SELECT TOP {0}
                    c_serial AS Serial,
                    c_result AS Result,
                    c_process_id AS ProcessId
                FROM checkinout_payments
                WHERE (c_result = 0 OR c_result IS NULL)
                ORDER BY c_serial
                """;
            
            var formattedSql = string.Format(sql, limit);
            var results = await connection.QueryAsync<PaymentRequest>(
                new CommandDefinition(formattedSql, commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            return results.ToList();
        }, cancellationToken);
    }

    public async Task UpdateResultAsync(long serial, int result, long? processId, CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            const string sql = """
                UPDATE checkinout_payments
                SET c_result = @Result,
                    c_process_id = @ProcessId
                WHERE c_serial = @Serial
                """;
            
            await connection.ExecuteAsync(
                new CommandDefinition(sql, new { Serial = serial, Result = result, ProcessId = processId }, 
                    commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            _logger.LogDebug("Updated result for serial {Serial}: Result={Result}, ProcessId={ProcessId}", 
                serial, result, processId);
        }, cancellationToken);
    }

    public async Task IncrementRetryCountAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            // Note: If retry_count column doesn't exist in the original table, 
            // this will need schema modification or alternative approach
            const string sql = """
                UPDATE checkinout_payments
                SET c_result = 0,
                    c_process_id = NULL
                WHERE c_serial = @Serial
                """;
            
            await connection.ExecuteAsync(
                new CommandDefinition(sql, new { Serial = serial }, 
                    commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            _logger.LogDebug("Reset serial {Serial} for retry. Error: {Error}", serial, errorMessage);
        }, cancellationToken);
    }

    public async Task MarkAsFailedAsync(long serial, string? errorMessage, CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            const string sql = """
                UPDATE checkinout_payments
                SET c_result = -1,
                    c_process_id = NULL
                WHERE c_serial = @Serial
                """;
            
            await connection.ExecuteAsync(
                new CommandDefinition(sql, new { Serial = serial }, 
                    commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            _logger.LogWarning("Marked serial {Serial} as failed. Error: {Error}", serial, errorMessage);
        }, cancellationToken);
    }

    public async Task ClearStaleProcessIdsAsync(CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            const string sql = """
                UPDATE checkinout_payments
                SET c_process_id = NULL
                WHERE c_process_id IS NOT NULL
                  AND (c_result = 0 OR c_result IS NULL)
                """;
            
            var affected = await connection.ExecuteAsync(
                new CommandDefinition(sql, commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            if (affected > 0)
            {
                _logger.LogInformation("Cleared {Count} stale process IDs on startup", affected);
            }
        }, cancellationToken);
    }

    public async Task SetProcessIdAsync(long serial, long processId, CancellationToken cancellationToken = default)
    {
        await _resiliencePipeline.ExecuteAsync(async _ =>
        {
            using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            
            const string sql = """
                UPDATE checkinout_payments
                SET c_process_id = @ProcessId
                WHERE c_serial = @Serial
                """;
            
            await connection.ExecuteAsync(
                new CommandDefinition(sql, new { Serial = serial, ProcessId = processId }, 
                    commandTimeout: _dbSettings.CommandTimeoutSeconds, cancellationToken: cancellationToken));
            
            _logger.LogDebug("Set process ID {ProcessId} for serial {Serial}", processId, serial);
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
