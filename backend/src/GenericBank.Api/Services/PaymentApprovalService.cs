using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.BulkPayment;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services;

public class PaymentApprovalService : IPaymentApprovalService
{
    private readonly IPaymentApprovalRepository _approvalRepository;
    private readonly IBulkPaymentJobRepository _jobRepository;
    private readonly BulkPaymentJobProcessor _processor;
    private readonly ICoreBankingProvider _coreBanking;
    private readonly IAuthService _authService;
    private readonly IEmailSender _emailSender;
    private readonly BankConfig _bankConfig;

    public PaymentApprovalService(
        IPaymentApprovalRepository approvalRepository,
        IBulkPaymentJobRepository jobRepository,
        BulkPaymentJobProcessor processor,
        ICoreBankingProvider coreBanking,
        IAuthService authService,
        IEmailSender emailSender,
        IOptions<BankConfig> bankConfig)
    {
        _approvalRepository = approvalRepository;
        _jobRepository = jobRepository;
        _processor = processor;
        _coreBanking = coreBanking;
        _authService = authService;
        _emailSender = emailSender;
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

        await _processor.ProcessJobAsync(approval.JobId);
        await NotifyCustomerAsync(approval.JobId, approved: true, reason: null);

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
        var job = await _jobRepository.GetJobByIdAsync(approval.JobId);
        if (job is not null)
        {
            var rows = await _jobRepository.GetJobRowsAsync(approval.JobId);
            var totalHeld = rows.Sum(r => r.HeldAmount ?? r.Amount);
            await _coreBanking.ReleaseFundsAsync(job.RemitterAccountId, totalHeld);
        }

        await NotifyCustomerAsync(approval.JobId, approved: false, reason);

        return (true, "Payment rejected.");
    }

    private async Task NotifyCustomerAsync(Guid jobId, bool approved, string? reason)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        if (job is null)
        {
            return;
        }
        var user = await _authService.GetUserAsync(job.UserId);
        if (user is null)
        {
            return;
        }
        await _emailSender.SendAsync(
            user.Email,
            $"{_bankConfig.DisplayName}: bulk payment {(approved ? "approved" : "rejected")}",
            EmailTemplates.ApprovalDecision(_bankConfig.DisplayName, jobId, approved, reason));
    }
}
