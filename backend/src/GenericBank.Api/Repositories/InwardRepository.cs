using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class InwardRepository : IInwardRepository
{
    private readonly IDbConnectionFactory _factory;
    public InwardRepository(IDbConnectionFactory factory) { _factory = factory; }

    private const string PaymentCols = @"p.id, p.reference, p.value_date, p.currency, p.amount, p.sender_name, p.sender_country,
        p.sender_bank_bic, p.beneficiary_account, p.beneficiary_name, p.purpose, p.charges, p.mt103_text, p.status,
        p.credited_account_id, p.posting_ref, p.name_score, p.name_reasons::text AS name_reasons,
        p.check_results::text AS check_results, p.review_reasons::text AS review_reasons,
        u.username AS decided_by_name, p.decided_at, p.rejection_reason, p.created_at";

    public async Task<Guid> InsertPaymentAsync(InwardPayment p, Guid? createdBy)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO inward_payments (reference, value_date, currency, amount, sender_name, sender_country, sender_bank_bic,
                 beneficiary_account, beneficiary_name, purpose, charges, mt103_text, created_by)
              VALUES (@Reference, @ValueDate, @Currency, @Amount, @SenderName, @SenderCountry, @SenderBankBic,
                 @BeneficiaryAccount, @BeneficiaryName, @Purpose, @Charges, @Mt103Text, @CreatedBy)
              RETURNING id",
            new
            {
                p.Reference, p.ValueDate, p.Currency, p.Amount, p.SenderName,
                p.SenderCountry, p.SenderBankBic, p.BeneficiaryAccount, p.BeneficiaryName, p.Purpose, p.Charges,
                p.Mt103Text, CreatedBy = createdBy
            });
    }

    public async Task<InwardPayment?> GetPaymentAsync(Guid id)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<InwardPayment>(
            $"SELECT {PaymentCols} FROM inward_payments p LEFT JOIN users u ON u.id = p.decided_by WHERE p.id = @Id", new { Id = id });
    }

    public async Task<InwardPayment?> GetPaymentByReferenceAsync(string reference)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QueryFirstOrDefaultAsync<InwardPayment>(
            $"SELECT {PaymentCols} FROM inward_payments p LEFT JOIN users u ON u.id = p.decided_by WHERE lower(p.reference) = lower(@Reference)",
            new { Reference = reference.Trim() });
    }

    public async Task<IReadOnlyList<InwardPayment>> ListPaymentsAsync(string? status)
    {
        using var conn = _factory.CreateConnection();
        var rows = await conn.QueryAsync<InwardPayment>(
            $@"SELECT {PaymentCols} FROM inward_payments p LEFT JOIN users u ON u.id = p.decided_by
               WHERE (@Status IS NULL AND p.status <> 'RETURNED' OR p.status = @Status) ORDER BY p.created_at DESC LIMIT 500",
            new { Status = status });
        return rows.ToList();
    }

    public async Task SetEvaluationAsync(Guid id, string status, string? checkResults, string? reviewReasons, int? nameScore, string? nameReasons)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE inward_payments SET status = @Status, check_results = @CheckResults::jsonb, review_reasons = @ReviewReasons::jsonb,
                 name_score = @NameScore, name_reasons = @NameReasons::jsonb, updated_at = now()
              WHERE id = @Id AND status <> 'CREDITED' AND status <> 'REJECTED'",
            new { Id = id, Status = status, CheckResults = checkResults, ReviewReasons = reviewReasons, NameScore = nameScore, NameReasons = nameReasons });
    }

    public async Task<bool> MarkCreditedAsync(Guid id, string accountId, string postingRef, Guid? decidedBy)
    {
        using var conn = _factory.CreateConnection();
        var n = await conn.ExecuteAsync(
            @"UPDATE inward_payments SET status = 'CREDITED', credited_account_id = @AccountId, posting_ref = @PostingRef,
                 decided_by = @DecidedBy, decided_at = CASE WHEN @DecidedBy IS NULL THEN decided_at ELSE now() END, updated_at = now()
              WHERE id = @Id AND status IN ('AWAITING_COVER', 'COVER_SIGHTED', 'PENDING_REVIEW')",
            new { Id = id, AccountId = accountId, PostingRef = postingRef, DecidedBy = decidedBy });
        return n > 0;
    }

    public async Task<bool> MarkRejectedAsync(Guid id, Guid decidedBy, string reason)
    {
        using var conn = _factory.CreateConnection();
        var n = await conn.ExecuteAsync(
            @"UPDATE inward_payments SET status = 'REJECTED', decided_by = @DecidedBy, decided_at = now(),
                 rejection_reason = @Reason, updated_at = now()
              WHERE id = @Id AND status = 'PENDING_REVIEW'",
            new { Id = id, DecidedBy = decidedBy, Reason = reason });
        return n > 0;
    }

    public async Task InsertCoverAsync(InwardCover c)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO inward_covers (id, message_type, cover_reference, related_reference, amount, currency, value_date, raw_text, payment_id)
              VALUES (@Id, @MessageType, @CoverReference, @RelatedReference, @Amount, @Currency, @ValueDate, @RawText, @PaymentId)",
            new
            {
                c.Id, c.MessageType, c.CoverReference, c.RelatedReference, c.Amount, c.Currency,
                c.ValueDate, c.RawText, c.PaymentId
            });
    }

    public async Task<InwardCover?> GetLatestCoverAsync(Guid paymentId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QueryFirstOrDefaultAsync<InwardCover>(
            "SELECT * FROM inward_covers WHERE payment_id = @PaymentId ORDER BY received_at DESC LIMIT 1", new { PaymentId = paymentId });
    }

    public async Task<InwardCover?> GetUnmatchedCoverAsync(string reference)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QueryFirstOrDefaultAsync<InwardCover>(
            "SELECT * FROM inward_covers WHERE payment_id IS NULL AND lower(related_reference) = lower(@Reference) ORDER BY received_at DESC LIMIT 1",
            new { Reference = reference.Trim() });
    }

    public async Task LinkCoverAsync(Guid coverId, Guid paymentId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("UPDATE inward_covers SET payment_id = @PaymentId WHERE id = @CoverId", new { CoverId = coverId, PaymentId = paymentId });
    }

    public async Task AddEventAsync(Guid paymentId, string ev, string? details, string actor)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "INSERT INTO inward_events (payment_id, event, details, actor) VALUES (@PaymentId, @Event, @Details, @Actor)",
            new { PaymentId = paymentId, Event = ev, Details = details, Actor = actor });
    }

    public async Task<IReadOnlyList<InwardEvent>> GetEventsAsync(Guid paymentId)
    {
        using var conn = _factory.CreateConnection();
        var rows = await conn.QueryAsync<InwardEvent>(
            "SELECT id, event, details, actor, created_at FROM inward_events WHERE payment_id = @PaymentId ORDER BY id", new { PaymentId = paymentId });
        return rows.ToList();
    }

    public async Task<InwardAccountInfo?> FindAccountAsync(string accountIdOrIban)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QueryFirstOrDefaultAsync<InwardAccountInfo>(
            @"SELECT a.account_id, a.customer_id, a.currency, a.is_active, a.is_frozen,
                     COALESCE(NULLIF(u.full_name, ''), u.username) AS holder_name,
                     COALESCE(u.is_active AND NOT u.is_locked, false) AS holder_active
              FROM mock_core_banking_accounts a
              LEFT JOIN users u ON u.core_banking_customer_id = a.customer_id AND u.role = 'CUSTOMER'
              WHERE upper(a.account_id) = upper(@Key) OR upper(a.iban) = upper(@Key)
              LIMIT 1",
            new { Key = accountIdOrIban.Trim() });
    }

    public async Task<IReadOnlyList<InwardCustomerOption>> GetCustomerOptionsAsync()
    {
        using var conn = _factory.CreateConnection();
        var rows = await conn.QueryAsync<InwardCustomerOption>(
            @"SELECT username, full_name, core_banking_customer_id FROM users
              WHERE role = 'CUSTOMER' AND is_active AND NOT is_locked AND core_banking_customer_id IS NOT NULL
              ORDER BY username");
        return rows.ToList();
    }
}
