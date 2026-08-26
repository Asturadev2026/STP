using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Workers;

/// <summary>Every 5 minutes, expires any PENDING payment approval past its expiry window (default 72h).</summary>
public class AutoRejectBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceProvider _services;
    private readonly ILogger<AutoRejectBackgroundService> _logger;

    public AutoRejectBackgroundService(IServiceProvider services, ILogger<AutoRejectBackgroundService> logger)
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
                await ExpirePendingApprovalsAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AutoRejectBackgroundService sweep failed.");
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

    private async Task ExpirePendingApprovalsAsync()
    {
        using var scope = _services.CreateScope();
        var approvalRepository = scope.ServiceProvider.GetRequiredService<IPaymentApprovalRepository>();
        var jobRepository = scope.ServiceProvider.GetRequiredService<IBulkPaymentJobRepository>();
        var coreBanking = scope.ServiceProvider.GetRequiredService<ICoreBankingProvider>();
        var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var bankConfig = scope.ServiceProvider.GetRequiredService<IOptions<BankConfig>>().Value;

        var expired = await approvalRepository.GetExpiredPendingAsync();
        foreach (var approval in expired)
        {
            await approvalRepository.DecideAsync(approval.Id, PaymentApprovalStatus.Expired, null, "Auto-expired: not actioned within the approval window.");
            await approvalRepository.InsertAuditAsync(approval.Id, "EXPIRED", null, "Auto-expired by system.");
            await jobRepository.UpdateJobStatusAsync(approval.JobId, BulkPaymentJobStatus.Expired, "Approval window expired without action.");

            var job = await jobRepository.GetJobByIdAsync(approval.JobId);
            if (job is not null)
            {
                // Mirrors PaymentApprovalService.RejectAsync: nothing reached processing, so
                // return the full amount reserved at submission.
                var rows = await jobRepository.GetJobRowsAsync(approval.JobId);
                await coreBanking.ReleaseFundsAsync(job.RemitterAccountId, rows.Sum(r => r.HeldAmount ?? r.Amount));

                var user = await authService.GetUserAsync(job.UserId);
                if (user is not null)
                {
                    await emailSender.SendAsync(
                        user.Email,
                        $"{bankConfig.DisplayName}: bulk payment expired",
                        EmailTemplates.ApprovalDecision(bankConfig.DisplayName, approval.JobId, approved: false, "Approval window expired."));
                }
            }

            _logger.LogInformation("Auto-expired approval {ApprovalId} for job {JobId}", approval.Id, approval.JobId);
        }
    }
}
