using Dapper;
using GenericBank.Api.Configuration;

namespace GenericBank.Api.Workers;

/// <summary>Pings the database every 5 minutes and records the result in system_health for the SuperAdmin dashboard.</summary>
public class HealthTrackerWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceProvider _services;
    private readonly ILogger<HealthTrackerWorker> _logger;

    public HealthTrackerWorker(IServiceProvider services, ILogger<HealthTrackerWorker> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckDatabaseAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HealthTrackerWorker check failed.");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CheckDatabaseAsync()
    {
        using var scope = _services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();

        var startedAt = DateTimeOffset.UtcNow;
        string status;
        string? error = null;
        try
        {
            using var conn = factory.CreateConnection();
            conn.Open();
            await conn.QueryAsync<int>("SELECT 1");
            status = "UP";
        }
        catch (Exception ex)
        {
            status = "DOWN";
            error = ex.Message;
        }

        var latencyMs = (int)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;

        using var writeConn = factory.CreateConnection();
        await writeConn.ExecuteAsync(
            @"INSERT INTO system_health (component, status, latency_ms, error_message)
              VALUES ('postgres', @Status, @LatencyMs, @Error)",
            new { Status = status, LatencyMs = latencyMs, Error = error });
    }
}
