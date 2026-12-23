using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Compliance;

namespace GenericBank.Api.Repositories;

public class ComplianceRepository : IComplianceRepository
{
    private readonly IDbConnectionFactory _factory;
    public ComplianceRepository(IDbConnectionFactory factory) { _factory = factory; }

    public async Task<IReadOnlyList<WatchlistEntry>> GetWatchlistAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<WatchlistEntry>(
            @"SELECT wc_ref, entity_name, entity_type, category, list_source, country, aliases, dob_or_reg, listed_date, risk_score, summary
              FROM compliance_watchlist WHERE is_active = true")).ToList();
    }

    public async Task<IReadOnlyList<AmlRule>> GetRulesAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<AmlRule>(
            "SELECT rule_code, rule_name, severity, score, regulation FROM compliance_aml_rules WHERE is_active = true ORDER BY rule_code")).ToList();
    }

    public async Task<IReadOnlyList<CountryRisk>> GetCountryRisksAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<CountryRisk>(
            "SELECT country_code, country_name, risk_rating, risk_score, rationale FROM compliance_country_risk")).ToList();
    }

    public async Task<IReadOnlyList<DecisionCode>> GetDecisionCodesAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<DecisionCode>(
            "SELECT code, label, outcome, guidance FROM compliance_decision_codes WHERE is_active = true ORDER BY sort_order")).ToList();
    }

    public async Task<BeneficiaryHistory> GetBeneficiaryHistoryAsync(Guid userId, string beneficiaryName, Guid excludeJobId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleAsync<BeneficiaryHistory>(
            @"SELECT count(*) FILTER (WHERE r.status = 'SUCCESS')::int AS settled_count,
                     count(*) FILTER (WHERE j.created_at > now() - interval '7 days' AND j.status NOT IN ('REJECTED','EXPIRED'))::int AS recent_count
              FROM bulk_payment_job_rows r JOIN bulk_payment_jobs j ON j.id = r.job_id
              WHERE j.user_id = @UserId AND j.id <> @JobId AND lower(r.beneficiary_name) = lower(@Name)",
            new { UserId = userId, JobId = excludeJobId, Name = beneficiaryName });
    }

    public async Task<decimal?> GetAverageSettledAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<decimal?>(
            @"SELECT avg(COALESCE(r.held_amount, r.amount)) FROM bulk_payment_job_rows r
              JOIN bulk_payment_jobs j ON j.id = r.job_id WHERE j.user_id = @UserId AND r.status = 'SUCCESS'",
            new { UserId = userId });
    }

    public async Task SaveScreeningAsync(Guid jobId, IReadOnlyList<ScreeningRecord> screenings, ComplianceCase? openCase)
    {
        using var conn = _factory.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        foreach (var s in screenings)
        {
            await conn.ExecuteAsync(
                @"INSERT INTO compliance_screenings
                    (job_id, row_index, screened_name, screened_country, amount, currency, wc_status, wc_top_score, wc_matches,
                     aml_score, aml_band, aml_status, triggered)
                  VALUES (@JobId, @RowIndex, @ScreenedName, @ScreenedCountry, @Amount, @Currency, @WcStatus, @WcTopScore,
                          @WcMatches::jsonb, @AmlScore, @AmlBand, @AmlStatus, @Triggered::jsonb)
                  ON CONFLICT (job_id, row_index) DO NOTHING", s, tx);
        }
        if (openCase is not null)
        {
            await conn.ExecuteAsync(
                @"INSERT INTO compliance_cases (job_id, flagged_rows, top_score, wc_hits) VALUES (@JobId, @FlaggedRows, @TopScore, @WcHits)
                  ON CONFLICT (job_id) DO NOTHING", openCase, tx);
            await conn.ExecuteAsync("UPDATE bulk_payment_jobs SET compliance_status = 'FLAGGED' WHERE id = @JobId", new { jobId }, tx);
        }
        tx.Commit();
    }

    public async Task<IReadOnlyList<ScreeningRecord>> GetScreeningsAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<ScreeningRecord>(
            @"SELECT id, job_id, row_index, screened_name, screened_country, amount, currency, wc_status, wc_top_score,
                     wc_matches::text AS wc_matches, aml_score, aml_band, aml_status, triggered::text AS triggered, screened_at
              FROM compliance_screenings WHERE job_id = @JobId ORDER BY row_index", new { JobId = jobId })).ToList();
    }

    private const string CaseSelect =
        @"SELECT c.job_id, c.status, c.flagged_rows, c.top_score, c.wc_hits, c.opened_at, c.escalated_at,
                 eu.username AS escalated_by_name, c.escalation_note, c.decided_at, du.username AS decided_by_name,
                 c.decision_code, c.decision_reason
          FROM compliance_cases c
          LEFT JOIN users eu ON eu.id = c.escalated_by LEFT JOIN users du ON du.id = c.decided_by";

    public async Task<ComplianceCase?> GetCaseAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<ComplianceCase>(CaseSelect + " WHERE c.job_id = @JobId", new { JobId = jobId });
    }

    public async Task<IReadOnlyList<ComplianceCaseListItem>> ListCasesAsync(string? status)
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<ComplianceCaseListItem>(
            @"SELECT c.job_id, c.status, c.flagged_rows, c.top_score, c.wc_hits, c.opened_at, u.username, j.currency,
                     COALESCE(t.total, 0) AS total_amount, j.total_rows, j.status AS job_status, c.decided_at, c.decision_code
              FROM compliance_cases c
              JOIN bulk_payment_jobs j ON j.id = c.job_id JOIN users u ON u.id = j.user_id
              LEFT JOIN (SELECT job_id, SUM(COALESCE(held_amount, amount)) AS total FROM bulk_payment_job_rows GROUP BY job_id) t ON t.job_id = c.job_id
              WHERE (@Status IS NULL OR c.status = @Status)
              ORDER BY CASE c.status WHEN 'ESCALATED' THEN 1 WHEN 'OPEN' THEN 2 ELSE 3 END, c.opened_at DESC LIMIT 500",
            new { Status = status })).ToList();
    }

    public async Task<ComplianceStats> GetStatsAsync()
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleAsync<ComplianceStats>(
            @"SELECT (SELECT count(*) FROM compliance_cases WHERE status = 'OPEN')::int AS open,
                     (SELECT count(*) FROM compliance_cases WHERE status = 'ESCALATED')::int AS escalated,
                     (SELECT count(*) FROM compliance_cases WHERE status = 'APPROVED')::int AS approved,
                     (SELECT count(*) FROM compliance_cases WHERE status = 'REJECTED')::int AS rejected,
                     (SELECT count(*) FROM compliance_screenings)::int AS screened,
                     (SELECT count(*) FROM compliance_screenings WHERE aml_status <> 'CLEAR' OR wc_status <> 'NO_MATCH')::int AS flagged,
                     (SELECT count(*) FROM compliance_screenings WHERE wc_status <> 'NO_MATCH')::int AS watchlist_hits");
    }

    public async Task<bool> EscalateAsync(Guid jobId, Guid userId, string note)
    {
        using var conn = _factory.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var n = await conn.ExecuteAsync(
            @"UPDATE compliance_cases SET status = 'ESCALATED', escalated_by = @UserId, escalated_at = now(), escalation_note = @Note
              WHERE job_id = @JobId AND status = 'OPEN'", new { JobId = jobId, UserId = userId, Note = note }, tx);
        if (n == 0) return false;
        await conn.ExecuteAsync("UPDATE bulk_payment_jobs SET compliance_status = 'ESCALATED' WHERE id = @JobId", new { JobId = jobId }, tx);
        tx.Commit();
        return true;
    }

    public async Task<bool> DecideAsync(Guid jobId, string newStatus, Guid userId, string decisionCode, string reason)
    {
        using var conn = _factory.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var n = await conn.ExecuteAsync(
            @"UPDATE compliance_cases SET status = @Status, decided_by = @UserId, decided_at = now(), decision_code = @Code, decision_reason = @Reason
              WHERE job_id = @JobId AND status = 'OPEN'",
            new { JobId = jobId, Status = newStatus, UserId = userId, Code = decisionCode, Reason = reason }, tx);
        if (n == 0) return false;
        await conn.ExecuteAsync("UPDATE bulk_payment_jobs SET compliance_status = 'CLEAR' WHERE id = @JobId", new { JobId = jobId }, tx);
        tx.Commit();
        return true;
    }
}
