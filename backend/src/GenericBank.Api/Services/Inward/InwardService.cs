using System.Text.Json;
using GenericBank.Api.DTOs.Inward;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.CoreBanking;

namespace GenericBank.Api.Services.Inward;

public interface IInwardService
{
    Task<(bool Success, string Message, Guid? PaymentId)> SubmitAsync(SubmitInwardRequest req, Guid userId, string actor);
    Task<(bool Success, string Message, string? Text)> BuildCoverAsync(BuildCoverRequest req);
    Task<(bool Success, string Message, List<CoverSendResult> Results)> SendCoverAsync(SendCoverRequest req, string actor);
    Task<(bool Success, string Message)> ApproveAsync(Guid paymentId, Guid userId, string actor);
    Task<(bool Success, string Message)> RejectAsync(Guid paymentId, Guid userId, string actor, string reason);
}

/// <summary>
/// The inward-remittance state machine. An MT103 is stored as AWAITING_COVER. When a matching
/// MT910 / MT942 line is sighted (in either arrival order) the cover is checked against the
/// MT103 (amount, currency, value date), then the beneficiary account and name are checked.
/// Everything passing auto-credits through the core-banking provider; any failure parks the
/// payment in PENDING_REVIEW for the Payment Team.
/// </summary>
public class InwardService : IInwardService
{
    private const string OurBic = "BKONMUMUXXX";
    private const string DefaultNameThreshold = "90";

    private readonly IInwardRepository _repo;
    private readonly ICoreBankingProvider _coreBanking;
    private readonly INameMatcher _nameMatcher;
    private readonly ISystemConfigRepository _config;
    private readonly IAuthRepository _auth;
    private readonly ILogger<InwardService> _logger;

    public InwardService(IInwardRepository repo, ICoreBankingProvider coreBanking, INameMatcher nameMatcher,
        ISystemConfigRepository config, IAuthRepository auth, ILogger<InwardService> logger)
    {
        _repo = repo; _coreBanking = coreBanking; _nameMatcher = nameMatcher; _config = config; _auth = auth; _logger = logger;
    }

    public async Task<(bool Success, string Message, Guid? PaymentId)> SubmitAsync(SubmitInwardRequest req, Guid userId, string actor)
    {
        var reference = req.Reference?.Trim() ?? "";
        var currency = req.Currency?.Trim().ToUpperInvariant() ?? "";
        var charges = req.Charges?.Trim().ToUpperInvariant() ?? "";
        if (reference.Length == 0 || reference.Length > 16) return (false, "Reference is required (max 16 characters, as in SWIFT :20:).", null);
        if (currency.Length != 3) return (false, "Currency must be a 3-letter code.", null);
        if (req.Amount <= 0) return (false, "Amount must be greater than zero.", null);
        if (charges is not ("OUR" or "SHA" or "BEN")) return (false, "Charges must be OUR, SHA or BEN.", null);
        if (string.IsNullOrWhiteSpace(req.SenderName)) return (false, "Sender name is required.", null);
        if (string.IsNullOrWhiteSpace(req.BeneficiaryAccount) || string.IsNullOrWhiteSpace(req.BeneficiaryName))
            return (false, "Beneficiary account and name are required.", null);
        if (await _repo.GetPaymentByReferenceAsync(reference) is not null)
            return (false, $"An inward payment with reference '{reference}' already exists.", null);

        var amount = Math.Round(req.Amount, 2);
        var mt103 = SwiftMessages.BuildMt103(reference, req.ValueDate, currency, amount, req.SenderName.Trim(), req.SenderCountry?.Trim(),
            req.SenderBankBic?.Trim().ToUpperInvariant(), req.BeneficiaryAccount.Trim(), req.BeneficiaryName.Trim(), req.Purpose?.Trim(), charges, OurBic);

        var payment = new InwardPayment
        {
            Reference = reference, ValueDate = req.ValueDate.ToDateTime(TimeOnly.MinValue), Currency = currency, Amount = amount,
            SenderName = req.SenderName.Trim(), SenderCountry = req.SenderCountry?.Trim(), SenderBankBic = req.SenderBankBic?.Trim().ToUpperInvariant(),
            BeneficiaryAccount = req.BeneficiaryAccount.Trim(), BeneficiaryName = req.BeneficiaryName.Trim(), Purpose = req.Purpose?.Trim(),
            Charges = charges, Mt103Text = mt103
        };
        var id = await _repo.InsertPaymentAsync(payment, userId);
        await _repo.AddEventAsync(id, "MT103_RECEIVED", $"MT103 {reference} stored for {amount:0.00} {currency}.", actor);

        // An account number that does not exist is bounced straight back to the sender. It is not
        // a decision for the Payment Team, so it never appears in their pages (status RETURNED is
        // hidden from the default list and only the outside-bank simulator shows it).
        if (await _repo.FindAccountAsync(payment.BeneficiaryAccount) is null)
        {
            var reason = $"Account not found: '{payment.BeneficiaryAccount}' does not exist at BankOne.";
            var checkJson = JsonSerializer.Serialize(new[] { new CheckResult("Account", false, reason) });
            await _repo.SetEvaluationAsync(id, "RETURNED", checkJson, JsonSerializer.Serialize(new[] { reason }), null, null);
            await _repo.AddEventAsync(id, "RETURNED", reason + " Payment returned to sender.", "system");
            await AuditAsync("INWARD_RETURNED", payment, null);
            return (true, "Returned by beneficiary bank: account not found.", id);
        }

        // A cover may have arrived before this MT103 — pick it up now.
        var early = await _repo.GetUnmatchedCoverAsync(reference);
        if (early is not null)
        {
            await _repo.LinkCoverAsync(early.Id, id);
            await _repo.AddEventAsync(id, "COVER_FOUND_ON_FILE", $"{early.MessageType} received earlier was matched on reference.", "system");
            var fresh = (await _repo.GetPaymentAsync(id))!;
            await EvaluateAsync(fresh, early);
            var after = await _repo.GetPaymentAsync(id);
            return (true, $"MT103 stored. Cover was already on file → {after!.Status}.", id);
        }
        return (true, "MT103 stored. Awaiting cover.", id);
    }

    public async Task<(bool Success, string Message, string? Text)> BuildCoverAsync(BuildCoverRequest req)
    {
        var type = req.MessageType?.ToUpperInvariant();
        if (req.PaymentIds.Count == 0) return (false, "Select at least one payment.", null);
        var payments = new List<InwardPayment>();
        foreach (var id in req.PaymentIds.Distinct())
        {
            var p = await _repo.GetPaymentAsync(id);
            if (p is null) return (false, "Payment not found.", null);
            if (p.Status != "AWAITING_COVER") return (false, $"Payment {p.Reference} is not awaiting cover.", null);
            payments.Add(p);
        }

        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        if (type == "MT910")
        {
            if (payments.Count != 1) return (false, "An MT910 covers exactly one payment.", null);
            var p = payments[0];
            return (true, "ok", SwiftMessages.BuildMt910($"COV{suffix}", p.Reference, DateOnly.FromDateTime(p.ValueDate), p.Currency, p.Amount, $"NOSTRO-{p.Currency}", p.SenderBankBic));
        }
        if (type == "MT942")
        {
            var currency = payments[0].Currency;
            if (payments.Any(p => p.Currency != currency)) return (false, "An MT942 is for one account/currency — pick payments in the same currency.", null);
            return (true, "ok", SwiftMessages.BuildMt942($"STM{suffix}", $"NOSTRO-{currency}", currency,
                payments.Select(p => (p.Reference, DateOnly.FromDateTime(p.ValueDate), p.Amount))));
        }
        return (false, "Message type must be MT910 or MT942.", null);
    }

    public async Task<(bool Success, string Message, List<CoverSendResult> Results)> SendCoverAsync(SendCoverRequest req, string actor)
    {
        var type = req.MessageType?.ToUpperInvariant();
        var text = req.MessageText ?? "";
        var results = new List<CoverSendResult>();

        List<ParsedCover> covers;
        if (type == "MT910")
        {
            var (ok, error, cover) = SwiftMessages.ParseMt910(text);
            if (!ok) return (false, error, results);
            covers = new() { cover! };
        }
        else if (type == "MT942")
        {
            var (ok, error, lines) = SwiftMessages.ParseMt942(text);
            if (!ok) return (false, error, results);
            covers = lines;
        }
        else return (false, "Message type must be MT910 or MT942.", results);

        foreach (var c in covers) results.Add(await ReceiveCoverAsync(type!, text, c, actor));
        return (true, $"{covers.Count} cover line(s) processed.", results);
    }

    private async Task<CoverSendResult> ReceiveCoverAsync(string type, string rawText, ParsedCover c, string actor)
    {
        var payment = await _repo.GetPaymentByReferenceAsync(c.RelatedReference);
        var cover = new InwardCover
        {
            Id = Guid.NewGuid(), MessageType = type, CoverReference = c.CoverReference, RelatedReference = c.RelatedReference,
            Amount = c.Amount, Currency = c.Currency, ValueDate = c.ValueDate.ToDateTime(TimeOnly.MinValue), RawText = rawText,
            PaymentId = null
        };

        if (payment is null)
        {
            await _repo.InsertCoverAsync(cover);
            return new CoverSendResult(c.RelatedReference, "STORED_UNMATCHED",
                "No MT103 with this reference yet. Cover kept on file and will be matched when the MT103 arrives.", null);
        }
        if (payment.Status != "AWAITING_COVER")
            return new CoverSendResult(c.RelatedReference, "IGNORED", $"Payment already {payment.Status}; cover not applied.", payment.Status);

        cover.PaymentId = payment.Id;
        await _repo.InsertCoverAsync(cover);
        await _repo.AddEventAsync(payment.Id, "COVER_RECEIVED",
            $"{type} received: {c.Amount:0.00} {c.Currency}, value date {c.ValueDate:yyyy-MM-dd}, cover ref {c.CoverReference ?? "-"}.", actor);
        await EvaluateAsync(payment, cover);
        var after = await _repo.GetPaymentAsync(payment.Id);
        return new CoverSendResult(c.RelatedReference, "MATCHED", $"Matched to MT103 → {after!.Status}.", after.Status);
    }

    private async Task EvaluateAsync(InwardPayment p, InwardCover cover)
    {
        await _repo.AddEventAsync(p.Id, "COVER_SIGHTED", "Cover matched to MT103 on reference (MT910 :21: = MT103 :20:).", "system");

        var checks = new List<CheckResult>();
        checks.Add(cover.Amount == p.Amount
            ? new("Amount", true, $"Cover and MT103 agree on {p.Amount:0.00}.")
            : new("Amount", false, $"Amount mismatch: cover {cover.Amount:0.00} vs MT103 {p.Amount:0.00}."));
        checks.Add(string.Equals(cover.Currency, p.Currency, StringComparison.OrdinalIgnoreCase)
            ? new("Currency", true, $"Both {p.Currency}.")
            : new("Currency", false, $"Currency mismatch: cover {cover.Currency} vs MT103 {p.Currency}."));
        checks.Add(cover.ValueDate.Date == p.ValueDate.Date
            ? new("Value date", true, $"Both {p.ValueDate:yyyy-MM-dd}.")
            : new("Value date", false, $"Value date mismatch: cover {cover.ValueDate:yyyy-MM-dd} vs MT103 {p.ValueDate:yyyy-MM-dd}."));

        var account = await _repo.FindAccountAsync(p.BeneficiaryAccount);
        int? nameScore = null;
        List<string>? nameReasons = null;
        if (account is null)
        {
            checks.Add(new("Account", false, $"Beneficiary account '{p.BeneficiaryAccount}' does not exist."));
        }
        else if (!account.IsActive || account.IsFrozen || !account.HolderActive)
        {
            var why = !account.IsActive ? "closed/inactive" : account.IsFrozen ? "frozen" : "customer is inactive or locked, or has no customer record";
            checks.Add(new("Account", false, $"Account {account.AccountId} is not usable: {why}."));
        }
        else
        {
            checks.Add(new("Account", true, $"Account {account.AccountId} exists and is active."));
            checks.Add(string.Equals(account.Currency, p.Currency, StringComparison.OrdinalIgnoreCase)
                ? new("Account currency", true, $"Account is in {account.Currency}.")
                : new("Account currency", false, $"Account is in {account.Currency} but the payment is in {p.Currency}."));
        }

        if (account?.HolderName is not null)
        {
            var threshold = await GetThresholdAsync();
            var match = _nameMatcher.Match(p.BeneficiaryName, account.HolderName);
            nameScore = match.Score; nameReasons = match.Reasons;
            checks.Add(match.Score >= threshold
                ? new("Beneficiary name", true, $"'{p.BeneficiaryName}' vs '{account.HolderName}': score {match.Score} (needs {threshold}).")
                : new("Beneficiary name", false, $"'{p.BeneficiaryName}' vs '{account.HolderName}': score {match.Score}, below the required {threshold}."));
        }

        var checkJson = JsonSerializer.Serialize(checks);
        var nameJson = nameReasons is null ? null : JsonSerializer.Serialize(nameReasons);
        var failures = checks.Where(c => !c.Passed).Select(c => c.Detail).ToList();

        if (failures.Count == 0)
        {
            var posting = await _coreBanking.PostInwardCreditAsync(p.Id.ToString(), account!.AccountId, p.Currency, p.Amount);
            if (posting.Success)
            {
                await _repo.SetEvaluationAsync(p.Id, "COVER_SIGHTED", checkJson, null, nameScore, nameJson);
                await _repo.MarkCreditedAsync(p.Id, account.AccountId, posting.PostingRef!, null);
                await _repo.AddEventAsync(p.Id, "CHECKS_PASSED", "All checks passed.", "system");
                await _repo.AddEventAsync(p.Id, "AUTO_CREDITED", $"Credited {p.Amount:0.00} {p.Currency} to {account.AccountId}. Posting {posting.PostingRef}.", "system");
                await AuditAsync("INWARD_AUTO_CREDIT", p, null);
                return;
            }
            failures.Add($"Core banking posting failed: {posting.Message}");
            checks.Add(new("Posting", false, posting.Message));
            checkJson = JsonSerializer.Serialize(checks);
        }

        await _repo.SetEvaluationAsync(p.Id, "PENDING_REVIEW", checkJson, JsonSerializer.Serialize(failures), nameScore, nameJson);
        await _repo.AddEventAsync(p.Id, "SENT_FOR_REVIEW", string.Join(" | ", failures), "system");
    }

    public async Task<(bool Success, string Message)> ApproveAsync(Guid paymentId, Guid userId, string actor)
    {
        var p = await _repo.GetPaymentAsync(paymentId);
        if (p is null) return (false, "Payment not found.");
        if (p.Status != "PENDING_REVIEW") return (false, $"Payment is {p.Status}, not pending review.");

        var account = await _repo.FindAccountAsync(p.BeneficiaryAccount);
        if (account is null) return (false, "Beneficiary account does not exist — it cannot be credited. Reject instead.");

        var posting = await _coreBanking.PostInwardCreditAsync(p.Id.ToString(), account.AccountId, p.Currency, p.Amount);
        if (!posting.Success) return (false, $"Credit failed: {posting.Message}");

        if (!await _repo.MarkCreditedAsync(p.Id, account.AccountId, posting.PostingRef!, userId))
            return (false, "Payment was already actioned.");
        await _repo.AddEventAsync(p.Id, "APPROVED", $"Approved by {actor} despite: {p.ReviewReasons}", actor);
        await _repo.AddEventAsync(p.Id, "CREDITED", $"Credited {p.Amount:0.00} {p.Currency} to {account.AccountId}. Posting {posting.PostingRef}.", actor);
        await AuditAsync("INWARD_APPROVED", p, userId);
        return (true, $"Approved and credited. Posting {posting.PostingRef}.");
    }

    public async Task<(bool Success, string Message)> RejectAsync(Guid paymentId, Guid userId, string actor, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return (false, "A rejection reason is required.");
        var p = await _repo.GetPaymentAsync(paymentId);
        if (p is null) return (false, "Payment not found.");
        if (!await _repo.MarkRejectedAsync(paymentId, userId, reason.Trim()))
            return (false, $"Payment is {p.Status}, not pending review.");
        await _repo.AddEventAsync(paymentId, "REJECTED", reason.Trim(), actor);
        await AuditAsync("INWARD_REJECTED", p, userId);
        return (true, "Payment rejected.");
    }

    private async Task<int> GetThresholdAsync()
    {
        var raw = await _config.GetValueAsync("inward_name_match_threshold");
        return int.TryParse(raw?.Trim('"'), out var t) ? Math.Clamp(t, 0, 100) : int.Parse(DefaultNameThreshold);
    }

    private async Task AuditAsync(string action, InwardPayment p, Guid? userId)
    {
        try
        {
            await _auth.InsertAuditLogAsync(userId, action, "SUCCESS",
                JsonSerializer.Serialize(new { reference = p.Reference, amount = p.Amount, currency = p.Currency }), null);
        }
        catch (Exception ex) { _logger.LogWarning(ex, "Audit log write failed for {Action}", action); }
    }
}
