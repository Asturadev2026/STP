using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.ChargeCalculation;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.FxRate;
using GenericBank.Api.Services.Interfaces;
using GenericBank.Api.Services.Llm;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services.BulkPayment;

/// <summary>
/// Processes the queued rows of a bulk payment job once it has been approved: resolves FX,
/// calculates charges, checks balance, submits to the core-banking provider, and records the
/// outcome. Re-entrant on already-processed rows (only rows still QUEUED are touched), so both
/// the approval action and the recovery worker can safely call this for the same job.
/// </summary>
public class BulkPaymentJobProcessor
{
    private readonly IBulkPaymentJobRepository _jobRepository;
    private readonly ICoreBankingProvider _coreBanking;
    private readonly IFxRateService _fxRateService;
    private readonly IChargeCalculationService _chargeService;
    private readonly ISwiftMessageGenerator _swiftMessageGenerator;
    private readonly IPaymentTeamNotificationResolver _notificationResolver;
    private readonly IAuthService _authService;
    private readonly IEmailSender _emailSender;
    private readonly BankConfig _bankConfig;
    private readonly ILogger<BulkPaymentJobProcessor> _logger;

    public BulkPaymentJobProcessor(
        IBulkPaymentJobRepository jobRepository,
        ICoreBankingProvider coreBanking,
        IFxRateService fxRateService,
        IChargeCalculationService chargeService,
        ISwiftMessageGenerator swiftMessageGenerator,
        IPaymentTeamNotificationResolver notificationResolver,
        IAuthService authService,
        IEmailSender emailSender,
        IOptions<BankConfig> bankConfig,
        ILogger<BulkPaymentJobProcessor> logger)
    {
        _jobRepository = jobRepository;
        _coreBanking = coreBanking;
        _fxRateService = fxRateService;
        _chargeService = chargeService;
        _swiftMessageGenerator = swiftMessageGenerator;
        _notificationResolver = notificationResolver;
        _authService = authService;
        _emailSender = emailSender;
        _bankConfig = bankConfig.Value;
        _logger = logger;
    }

    public async Task ProcessJobAsync(Guid jobId)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        if (job is null)
        {
            _logger.LogWarning("ProcessJobAsync called for unknown job {JobId}", jobId);
            return;
        }

        var user = await _authService.GetUserAsync(job.UserId);
        if (user?.CoreBankingCustomerId is null)
        {
            await _jobRepository.UpdateJobStatusAsync(jobId, BulkPaymentJobStatus.Failed, "No core-banking customer profile linked to the submitting user.");
            return;
        }

        await _jobRepository.UpdateJobStatusAsync(jobId, BulkPaymentJobStatus.Processing);

        var rows = await _jobRepository.GetQueuedRowsAsync(jobId);

        // Rows are independent — each mutates only its own row/counters/held-funds via atomic,
        // row-keyed DB statements — so they're safe to process concurrently instead of one at a
        // time. That matters a lot here specifically: every successful row makes its own ~9s
        // OpenAI call for the SWIFT message, so a sequential N-row job took roughly N×9s.
        // Bounded (not unbounded) so a very large batch doesn't fire dozens of simultaneous
        // OpenAI calls or Neon connections at once.
        const int maxConcurrentRows = 5;
        using var throttle = new SemaphoreSlim(maxConcurrentRows);
        var rowTasks = rows.Select(async row =>
        {
            await throttle.WaitAsync();
            try
            {
                var result = await ProcessRowAsync(job, row, user.CoreBankingCustomerId, user.CustomerSegment ?? "RETAIL", user.FullName ?? user.Username);
                return new StpPaymentResultRow(row.BeneficiaryName, row.Amount, row.Currency, result.Status, result.RemittanceReference, result.Reason, result.SwiftMessage);
            }
            finally
            {
                throttle.Release();
            }
        });
        var resultRows = (await Task.WhenAll(rowTasks)).ToList();

        var finalJob = await _jobRepository.GetJobByIdAsync(jobId);
        var finalStatus = finalJob!.FailedCount == finalJob.TotalRows ? BulkPaymentJobStatus.Failed : BulkPaymentJobStatus.Completed;
        await _jobRepository.UpdateJobStatusAsync(jobId, finalStatus);

        await _emailSender.SendAsync(
            user.Email,
            $"{_bankConfig.DisplayName}: bulk payment finished processing",
            EmailTemplates.JobCompleted(_bankConfig.DisplayName, jobId, finalJob.SuccessCount, finalJob.FailedCount));

        if (resultRows.Count > 0)
        {
            await NotifyStpResultAsync(job, user, finalJob, resultRows);
        }
    }

    private async Task NotifyStpResultAsync(BulkPaymentJob job, User user, BulkPaymentJob finalJob, List<StpPaymentResultRow> resultRows)
    {
        var recipients = new HashSet<string>(await _notificationResolver.ResolveAsync(job.UserId), StringComparer.OrdinalIgnoreCase)
        {
            user.Email
        };
        var body = EmailTemplates.StpPaymentResult(
            _bankConfig.DisplayName, user.Username, user.CoreBankingCustomerId, job.RemitterAccountId,
            job.Id, job.CreatedAt, finalJob.TotalRows, finalJob.SuccessCount, finalJob.FailedCount, resultRows);

        foreach (var email in recipients)
        {
            await _emailSender.SendAsync(email, $"{_bankConfig.DisplayName} — STP Payment Result [Payment Team]", body);
        }
    }

    private record RowOutcome(string Status, string? RemittanceReference, string? Reason, string? SwiftMessage);

    private async Task<RowOutcome> ProcessRowAsync(BulkPaymentJob job, BulkPaymentJobRow row, string customerId, string customerSegment, string remitterName)
    {
        const string chargeOption = "OUR";
        try
        {
            var fxRate = await _fxRateService.GetRateAsync(customerId, row.Currency, job.Currency) ?? 1m;
            var charges = await _chargeService.CalculateAsync(row.Currency, customerSegment, chargeOption, row.Amount);

            var accounts = await _coreBanking.GetCustomerAccountsAsync(customerId);
            var remitterAccount = accounts.FirstOrDefault(a => a.AccountId == job.RemitterAccountId);
            if (remitterAccount is null)
            {
                await _jobRepository.MarkRowFailedAsync(row.Id, "Remitter account not found at time of processing.");
                await _jobRepository.InsertRemittanceHistoryAsync(job.Id, row.Id, "FAILED", null, null, row.Amount, row.Currency, fxRate, charges.Total, "Remitter account not found");
                await _jobRepository.IncrementJobCountersAsync(job.Id, success: false);
                await _coreBanking.ReleaseFundsAsync(job.RemitterAccountId, row.HeldAmount ?? row.Amount);
                return new RowOutcome("FAILED", null, "Remitter account not found", null);
            }

            var result = await _coreBanking.SubmitRemittanceAsync(new RemittanceRequest(
                job.RemitterAccountId, row.BeneficiaryName, row.BeneficiaryAccountId, row.Iban, row.Bic,
                row.Currency, row.Amount, row.PurposeCode, row.CountryCode));

            if (!result.Success)
            {
                await _jobRepository.MarkRowFailedAsync(row.Id, result.Message);
                await _jobRepository.InsertRemittanceHistoryAsync(job.Id, row.Id, "FAILED", result.RemittanceId, null, row.Amount, row.Currency, fxRate, charges.Total, result.Message);
                await _jobRepository.IncrementJobCountersAsync(job.Id, success: false);
                // This row's held amount (in the remitter account's currency) was reserved at
                // submission; it never settled, so return it.
                await _coreBanking.ReleaseFundsAsync(job.RemitterAccountId, row.HeldAmount ?? row.Amount);
                return new RowOutcome("FAILED", result.RemittanceId, result.Message, null);
            }

            var settlementRef = await _coreBanking.GetSettlementReferenceAsync(result.RemittanceId!);
            var remittanceId = await _jobRepository.InsertRemittanceHistoryAsync(
                job.Id, row.Id, "SUCCESS", result.RemittanceId, settlementRef, row.Amount, row.Currency, fxRate, charges.Total, null);
            await _jobRepository.MarkRowSuccessAsync(row.Id, fxRate, charges.Total, remittanceId);
            await _jobRepository.IncrementJobCountersAsync(job.Id, success: true);

            // The SWIFT message text is entirely LLM-generated, not assembled from a C# template
            // — see ISwiftMessageGenerator for why (this app has no real correspondent-bank /
            // address data to fill every field a real message would carry).
            var swiftMessage = await _swiftMessageGenerator.GenerateAsync(new SwiftMessageContext(
                RemittanceReference: settlementRef ?? result.RemittanceId!,
                ValueDate: DateOnly.FromDateTime(DateTime.UtcNow),
                Currency: row.Currency,
                Amount: row.Amount,
                RemitterAccountId: job.RemitterAccountId,
                RemitterName: remitterName,
                BeneficiaryName: row.BeneficiaryName,
                BeneficiaryAccountOrIban: row.Iban ?? row.BeneficiaryAccountId,
                BeneficiaryBic: row.Bic,
                BeneficiaryCountry: row.CountryCode,
                ChargeOption: chargeOption,
                PurposeCode: row.PurposeCode));

            return new RowOutcome("SUCCESS", settlementRef ?? result.RemittanceId, null, swiftMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing row {RowId} of job {JobId}", row.Id, job.Id);
            await _jobRepository.MarkRowFailedAsync(row.Id, "Unexpected error during processing.");
            await _jobRepository.IncrementJobCountersAsync(job.Id, success: false);
            await _coreBanking.ReleaseFundsAsync(job.RemitterAccountId, row.HeldAmount ?? row.Amount);
            return new RowOutcome("FAILED", null, "Unexpected error during processing.", null);
        }
    }
}
