using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.BulkPayment;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services;

public class PaymentApprovalService : IPaymentApprovalService
{
    private readonly IPaymentApprovalRepository _approvalRepository;
    private readonly IBulkPaymentJobRepository _jobRepository;
    private readonly ICoreBankingProvider _coreBanking;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentApprovalService> _logger;
    private readonly BankConfig _bankConfig;

    public PaymentApprovalService(
        IPaymentApprovalRepository approvalRepository,
        IBulkPaymentJobRepository jobRepository,
        ICoreBankingProvider coreBanking,
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentApprovalService> logger,
        IOptions<BankConfig> bankConfig)
    {
        _approvalRepository = approvalRepository;
        _jobRepository = jobRepository;
        _coreBanking = coreBanking;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _bankConfig = bankConfig.Value;
    }

    public Task<IReadOnlyList<PendingApprovalListItem>> GetPendingAsync() => _approvalRepository.GetPendingAsync();

    public async Task<(BulkPaymentJob Job, IReadOnlyList<BulkPaymentJobRow> Rows, PaymentApproval Approval)?> GetDetailAsync(Guid jobId)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        var approval = await _approvalRepository.GetByJobIdAsync(jobId);
        if (job is null || approval is null)
        {
            return null;
        }
        var rows = await _jobRepository.GetJobRowsAsync(jobId);
        return (job, rows, approval);
    }

    public async Task<(bool Success, string Message)> ApproveAsync(Guid approvalId, Guid actorId)
    {
        var approval = await _approvalRepository.GetByIdAsync(approvalId);
        if (approval is null || approval.Status != PaymentApprovalStatus.Pending)
        {
            return (false, "Approval not found or already decided.");
        }

        await _approvalRepository.DecideAsync(approvalId, PaymentApprovalStatus.Approved, actorId, null);
        await _approvalRepository.InsertAuditAsync(approvalId, "APPROVED", actorId, null);

        // Settlement — including the OpenAI-backed SWIFT message generation, which alone can
        // take several seconds per successful row — and the resulting emails run in the
        // background so the RM's approve click returns immediately instead of blocking on
        // external API calls they have no reason to wait on. A fresh DI scope is used since
        // this outlives the request's own scope (same pattern as AutoRejectBackgroundService /
        // BulkPaymentRecoveryWorker); BulkPaymentRecoveryWorker is also the safety net if the
        // process is interrupted mid-flight before this finishes.
        var jobId = approval.JobId;
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            try
            {
                var processor = scope.ServiceProvider.GetRequiredService<BulkPaymentJobProcessor>();
                await processor.ProcessJobAsync(jobId);
                await NotifyCustomerAsync(scope.ServiceProvider, jobId, approved: true, reason: null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background approval processing failed for job {JobId}", jobId);
            }
        });

        return (true, "Payment approved and processing has started.");
    }

    public async Task<(bool Success, string Message)> RejectAsync(Guid approvalId, Guid actorId, string reason)
    {
        var approval = await _approvalRepository.GetByIdAsync(approvalId);
        if (approval is null || approval.Status != PaymentApprovalStatus.Pending)
        {
            return (false, "Approval not found or already decided.");
        }

        await _approvalRepository.DecideAsync(approvalId, PaymentApprovalStatus.Rejected, actorId, reason);
        await _approvalRepository.InsertAuditAsync(approvalId, "REJECTED", actorId, reason);
        await _jobRepository.UpdateJobStatusAsync(approval.JobId, BulkPaymentJobStatus.Rejected, reason);

        // None of the job's rows ever reached processing, so the full amount reserved at
        // submission (BulkPaymentService.SubmitJobAsync) is returned to the remitter account.
        // This stays synchronous — it's a fast DB update the caller should be able to rely on
        // having happened by the time this method returns, unlike the notification email below.
        var job = await _jobRepository.GetJobByIdAsync(approval.JobId);
        if (job is not null)
        {
            var rows = await _jobRepository.GetJobRowsAsync(approval.JobId);
            var totalHeld = rows.Sum(r => r.HeldAmount ?? r.Amount);
            await _coreBanking.ReleaseFundsAsync(job.RemitterAccountId, totalHeld);
        }

        var jobId = approval.JobId;
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            try
            {
                await NotifyCustomerAsync(scope.ServiceProvider, jobId, approved: false, reason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background rejection notification failed for job {JobId}", jobId);
            }
        });

        return (true, "Payment rejected.");
    }

    private async Task NotifyCustomerAsync(IServiceProvider services, Guid jobId, bool approved, string? reason)
    {
        var jobRepository = services.GetRequiredService<IBulkPaymentJobRepository>();
        var authService = services.GetRequiredService<IAuthService>();
        var emailSender = services.GetRequiredService<IEmailSender>();

        var job = await jobRepository.GetJobByIdAsync(jobId);
        if (job is null)
        {
            return;
        }
        var user = await authService.GetUserAsync(job.UserId);
        if (user is null)
        {
            return;
        }
        await emailSender.SendAsync(
            user.Email,
            $"{_bankConfig.DisplayName}: bulk payment {(approved ? "approved" : "rejected")}",
            EmailTemplates.ApprovalDecision(_bankConfig.DisplayName, jobId, approved, reason));
    }
}
