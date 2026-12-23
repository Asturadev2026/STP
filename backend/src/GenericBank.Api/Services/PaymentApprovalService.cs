using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.BulkPayment;
using GenericBank.Api.Services.Compliance;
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
    private readonly IComplianceRepository _compliance;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentApprovalService> _logger;
    private readonly BankConfig _bankConfig;

    public PaymentApprovalService(
        IPaymentApprovalRepository approvalRepository,
        IBulkPaymentJobRepository jobRepository,
        ICoreBankingProvider coreBanking,
        IComplianceRepository compliance,
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentApprovalService> logger,
        IOptions<BankConfig> bankConfig)
    {
        _approvalRepository = approvalRepository;
        _jobRepository = jobRepository;
        _coreBanking = coreBanking;
        _compliance = compliance;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _bankConfig = bankConfig.Value;
    }

    public Task<IReadOnlyList<PendingApprovalListItem>> GetPendingAsync() => _approvalRepository.GetPendingAsync();

    public async Task<(BulkPaymentJob Job, IReadOnlyList<BulkPaymentJobRow> Rows, PaymentApproval Approval)?> GetDetailAsync(Guid jobId)
    {
        var jobTask = _jobRepository.GetJobByIdAsync(jobId);
        var approvalTask = _approvalRepository.GetByJobIdAsync(jobId);
        var rowsTask = _jobRepository.GetJobRowsAsync(jobId);
        await Task.WhenAll(jobTask, approvalTask, rowsTask);
        var job = jobTask.Result;
        var approval = approvalTask.Result;
        if (job is null || approval is null)
        {
            return null;
        }
        return (job, rowsTask.Result, approval);
    }

    // For a flagged payment the RM must give a reason code and a written explanation; an
    // escalated payment is parked with the Security Team and cannot be actioned here.
    private async Task<(bool Ok, string? Error, ComplianceCase? Case)> CheckComplianceAsync(
        Guid jobId, string outcome, string? decisionCode, string? explanation)
    {
        var c = await _compliance.GetCaseAsync(jobId);
        if (c is null || c.Status is "APPROVED" or "REJECTED") return (true, null, null);
        if (c.Status == "ESCALATED")
            return (false, "This payment is escalated to the Security Team and is pending their decision.", c);
        if (string.IsNullOrWhiteSpace(decisionCode))
            return (false, "This payment is flagged. Choose a decision reason code.", c);
        var code = (await _compliance.GetDecisionCodesAsync()).FirstOrDefault(d => d.Code == decisionCode);
        if (code is null || code.Outcome != outcome)
            return (false, $"Decision code '{decisionCode}' does not apply to a {outcome.ToLowerInvariant()} decision.", c);
        if ((explanation ?? "").Trim().Length < 10)
            return (false, "This payment is flagged. Write an explanation of at least 10 characters.", c);
        return (true, null, c);
    }

    public async Task<(bool Success, string Message)> EscalateAsync(Guid approvalId, Guid actorId, string note)
    {
        var approval = await _approvalRepository.GetByIdAsync(approvalId);
        if (approval is null || approval.Status != PaymentApprovalStatus.Pending)
            return (false, "Approval not found or already decided.");
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length < 5)
            return (false, "Add a short note explaining why this is escalated.");
        var c = await _compliance.GetCaseAsync(approval.JobId);
        if (c is null) return (false, "This payment has no compliance flag to escalate.");
        if (!await _compliance.EscalateAsync(approval.JobId, actorId, note.Trim()))
            return (false, c.Status == "ESCALATED" ? "Already escalated." : "This case is already decided.");
        await _approvalRepository.InsertAuditAsync(approvalId, "ESCALATED", actorId, note.Trim());
        return (true, "Escalated to the Security Team. The payment stays pending.");
    }

    public async Task<(bool Success, string Message)> ApproveAsync(Guid approvalId, Guid actorId, string? decisionCode = null, string? explanation = null)
    {
        var approval = await _approvalRepository.GetByIdAsync(approvalId);
        if (approval is null || approval.Status != PaymentApprovalStatus.Pending)
        {
            return (false, "Approval not found or already decided.");
        }

        var check = await CheckComplianceAsync(approval.JobId, "APPROVE", decisionCode, explanation);
        if (!check.Ok) return (false, check.Error!);
        if (check.Case is not null)
        {
            if (!await _compliance.DecideAsync(approval.JobId, "APPROVED", actorId, decisionCode!, explanation!.Trim()))
                return (false, "This case was already actioned.");
        }

        await _approvalRepository.DecideAsync(approvalId, PaymentApprovalStatus.Approved, actorId, null);
        await _approvalRepository.InsertAuditAsync(approvalId, "APPROVED", actorId,
            check.Case is null ? null : $"Flagged payment approved. {decisionCode}: {explanation!.Trim()}");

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

    public async Task<(bool Success, string Message)> RejectAsync(Guid approvalId, Guid actorId, string reason, string? decisionCode = null)
    {
        var approval = await _approvalRepository.GetByIdAsync(approvalId);
        if (approval is null || approval.Status != PaymentApprovalStatus.Pending)
        {
            return (false, "Approval not found or already decided.");
        }

        var check = await CheckComplianceAsync(approval.JobId, "REJECT", decisionCode, reason);
        if (!check.Ok) return (false, check.Error!);
        if (check.Case is not null)
        {
            if (!await _compliance.DecideAsync(approval.JobId, "REJECTED", actorId, decisionCode!, reason.Trim()))
                return (false, "This case was already actioned.");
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
