using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.BulkPayment;

namespace GenericBank.Api.Workers;

/// <summary>
/// Recovery-only: picks up jobs left in PROCESSING with rows still QUEUED (e.g. after a crash
/// mid-processing) and resumes them. Not the primary processing path — that happens synchronously
/// when an RM approves a payment (see PaymentApprovalService.ApproveAsync).
/// </summary>
public class BulkPaymentRecoveryWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(2);

    private readonly IServiceProvider _services;
    private readonly ILogger<BulkPaymentRecoveryWorker> _logger;

    public BulkPaymentRecoveryWorker(IServiceProvider services, ILogger<BulkPaymentRecoveryWorker> logger)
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
                await RecoverStuckJobsAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BulkPaymentRecoveryWorker sweep failed.");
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

    private async Task RecoverStuckJobsAsync()
    {
        using var scope = _services.CreateScope();
        var jobRepository = scope.ServiceProvider.GetRequiredService<IBulkPaymentJobRepository>();
        var processor = scope.ServiceProvider.GetRequiredService<BulkPaymentJobProcessor>();

        var stuckJobIds = await jobRepository.GetStuckProcessingJobIdsAsync();
        foreach (var jobId in stuckJobIds)
        {
            _logger.LogWarning("Recovering stuck job {JobId}", jobId);
            await processor.ProcessJobAsync(jobId);
        }
    }
}
