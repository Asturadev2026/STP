using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Compliance;
using GenericBank.Api.Services.BulkPayment;
using GenericBank.Api.Services.ChargeCalculation;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.FxRate;
using GenericBank.Api.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services;

public class BulkPaymentService : IBulkPaymentService
{
    private readonly ICoreBankingProvider _coreBanking;
    private readonly IFxRateService _fxRateService;
    private readonly IChargeCalculationService _chargeService;
    private readonly IComplianceScreeningService _screening;
    private readonly IBulkPaymentJobRepository _jobRepository;
    private readonly IBulkPaymentDraftRepository _draftRepository;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ILogger<BulkPaymentService> _logger;
    private readonly BankConfig _bankConfig;

    public BulkPaymentService(
        ICoreBankingProvider coreBanking,
        IFxRateService fxRateService,
        IChargeCalculationService chargeService,
        IComplianceScreeningService screening,
        IBulkPaymentJobRepository jobRepository,
        IBulkPaymentDraftRepository draftRepository,
        IServiceScopeFactory scopeFactory,
        IDbConnectionFactory dbFactory,
        ILogger<BulkPaymentService> logger,
        IOptions<BankConfig> bankConfig)
    {
        _coreBanking = coreBanking;
        _fxRateService = fxRateService;
        _chargeService = chargeService;
        _screening = screening;
        _jobRepository = jobRepository;
        _draftRepository = draftRepository;
        _scopeFactory = scopeFactory;
        _dbFactory = dbFactory;
        _logger = logger;
        _bankConfig = bankConfig.Value;
    }

    public Task<IReadOnlyList<CustomerAccount>> GetAccountsAsync(string customerId) => _coreBanking.GetCustomerAccountsAsync(customerId);

    public Task<Dictionary<string, decimal>> GetFxRatesAsync() => _fxRateService.GetAllRatesAsync();

    public async Task<DropdownsResponse> GetDropdownsAsync()
    {
        using var conn = _dbFactory.CreateConnection();
        var currencies = (await conn.QueryAsync<CodeNameItem>(
            "SELECT code AS \"Code\", name AS \"Name\" FROM currencies WHERE is_active = true ORDER BY code")).ToList();
        var countries = (await conn.QueryAsync<CodeNameItem>(
            "SELECT code AS \"Code\", name AS \"Name\" FROM countries WHERE is_active = true ORDER BY name")).ToList();
        var purposeCodes = (await conn.QueryAsync<CodeNameItem>(
            "SELECT code AS \"Code\", description AS \"Name\" FROM purpose_codes WHERE is_active = true ORDER BY code")).ToList();

        return new DropdownsResponse(currencies, countries, purposeCodes);
    }

    public async Task<SubmitBulkPaymentResponse> SubmitJobAsync(Guid userId, string customerId, string customerSegment, SubmitBulkPaymentRequest request)
    {
        var accounts = await _coreBanking.GetCustomerAccountsAsync(customerId);
        var remitterAccount = accounts.FirstOrDefault(a => a.AccountId == request.RemitterAccountId);
        if (remitterAccount is null)
        {
            return new SubmitBulkPaymentResponse(false, "Remitter account not found.", null);
        }
        if (!remitterAccount.IsActive || remitterAccount.IsFrozen)
        {
            return new SubmitBulkPaymentResponse(false, "Remitter account is not available for payments.", null);
        }

        // Each row's amount is in its own beneficiary currency, which may differ from the
        // remitter account's currency (e.g. sending a EUR-denominated payment out of a USD
        // account) — it must be FX-converted into the remitter account's currency before it
        // means anything against that account's balance. heldAmounts[i] is persisted as
        // BulkPaymentJobRow.HeldAmount so any later release (reject/expiry/row failure) returns
        // exactly what was actually taken, not a fresh (possibly rate-drifted) reconversion.
        var heldAmounts = new decimal[request.Rows.Count];
        decimal totalAmount = 0m;
        for (var i = 0; i < request.Rows.Count; i++)
        {
            var row = request.Rows[i];
            var rate = await _fxRateService.GetRateAsync(customerId, row.Currency, remitterAccount.Currency) ?? 1m;
            var held = Math.Round(row.Amount * rate, 2);
            heldAmounts[i] = held;
            totalAmount += held;
        }

        if (totalAmount > remitterAccount.AvailableBalance)
        {
            return new SubmitBulkPaymentResponse(false, "Insufficient available balance for this batch.", null);
        }

        // Funds are reserved (debited) now, at submission — not left untouched until settlement —
        // so the balance reflects pending payments immediately. Released back on reject/expiry/row
        // failure; see BulkPaymentJobProcessor, PaymentApprovalService.RejectAsync, and
        // AutoRejectBackgroundService.
        if (!await _coreBanking.HoldFundsAsync(request.RemitterAccountId, totalAmount))
        {
            return new SubmitBulkPaymentResponse(false, "Insufficient available balance for this batch.", null);
        }

        var job = new BulkPaymentJob
        {
            UserId = userId,
            RemitterAccountId = request.RemitterAccountId,
            Currency = request.Currency,
            TotalRows = request.Rows.Count,
            Status = BulkPaymentJobStatus.AwaitingApproval
        };
        var jobId = await _jobRepository.CreateJobAsync(job);

        var rows = request.Rows.Select((r, index) => new BulkPaymentJobRow
        {
            RowIndex = index,
            Status = BulkPaymentRowStatus.Queued,
            BeneficiaryName = r.BeneficiaryName,
            BeneficiaryAccountId = r.BeneficiaryAccountId,
            Iban = r.Iban,
            Bic = r.Bic,
            Currency = r.Currency,
            Amount = r.Amount,
            HeldAmount = heldAmounts[index],
            CountryCode = r.CountryCode,
            PurposeCode = r.PurposeCode
        }).ToList();
        await _jobRepository.CreateJobRowsAsync(jobId, rows);

        var approvalHours = 72;
        await _jobRepository.CreateApprovalAsync(jobId, DateTimeOffset.UtcNow.AddHours(approvalHours));

        // Compliance screening (AML rules + watchlist names). It never blocks the payment: a flag
        // simply opens a case that the RM sees and decides on (approve / reject / escalate).
        try
        {
            var home = string.IsNullOrWhiteSpace(_bankConfig.HomeCurrency) ? "USD" : _bankConfig.HomeCurrency.ToUpperInvariant();
            var inputs = new List<ScreenRowInput>();
            for (var i = 0; i < request.Rows.Count; i++)
            {
                var r = request.Rows[i];
                var toHome = await _fxRateService.GetRateAsync(customerId, r.Currency, home) ?? 1m;
                inputs.Add(new ScreenRowInput(i, r.BeneficiaryName, r.CountryCode, r.Currency, r.Amount, Math.Round(r.Amount * toHome, 2), r.PurposeCode));
            }
            await _screening.ScreenJobAsync(jobId, userId, inputs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Compliance screening failed for job {JobId}", jobId);
        }

        // Notifying RMs/payment-team is a side effect the submitting customer has no reason to
        // wait on — backgrounded (fresh DI scope, same pattern as PaymentApprovalService) so
        // "submit" responds as soon as the job itself is safely recorded.
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            try
            {
                await NotifyRmsAsync(scope.ServiceProvider, jobId, userId, totalAmount, request.Currency);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background RM notification failed for job {JobId}", jobId);
            }
        });

        return new SubmitBulkPaymentResponse(true, "Bulk payment submitted and awaiting approval.", jobId);
    }

    public async Task<JobStatusResponse?> GetStatusAsync(Guid jobId, Guid userId)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        if (job is null || job.UserId != userId)
        {
            return null;
        }

        var rows = await _jobRepository.GetJobRowsAsync(jobId);
        return new JobStatusResponse(
            job.Id, job.Status, job.TotalRows, job.ProcessedRows, job.SuccessCount, job.FailedCount,
            job.CreatedAt, job.CompletedAt,
            rows.Select(r => new JobRowStatusResponse(r.RowIndex, r.Status, r.BeneficiaryName, r.Amount, r.Charges, r.RemittanceId?.ToString(), r.ErrorMessage)).ToList());
    }

    public Task<IReadOnlyList<BulkPaymentJob>> GetMyPaymentsAsync(Guid userId) => _jobRepository.GetJobsByUserAsync(userId);

    public Task<string?> GetDraftAsync(Guid userId) => _draftRepository.GetDraftAsync(userId);

    public Task SaveDraftAsync(Guid userId, string payloadJson) => _draftRepository.SaveDraftAsync(userId, payloadJson);

    public Task DeleteDraftAsync(Guid userId) => _draftRepository.DeleteDraftAsync(userId);

    private async Task NotifyRmsAsync(IServiceProvider services, Guid jobId, Guid submittingUserId, decimal totalAmount, string currency)
    {
        var notificationResolver = services.GetRequiredService<IPaymentTeamNotificationResolver>();
        var emailSender = services.GetRequiredService<IEmailSender>();

        var recipients = await notificationResolver.ResolveAsync(submittingUserId);
        foreach (var email in recipients)
        {
            await emailSender.SendAsync(
                email,
                $"{_bankConfig.DisplayName}: bulk payment awaiting approval",
                Email.EmailTemplates.ApprovalNeeded(_bankConfig.DisplayName, jobId, totalAmount, currency));
        }
    }
}
