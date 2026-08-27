using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class AdminRepository : IAdminRepository
{
    private readonly IDbConnectionFactory _factory;

    public AdminRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<UserListItem>> GetUsersAsync(UserListFilter filter)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<UserListItem>(
            @"SELECT id AS ""Id"", username AS ""Username"", full_name AS ""FullName"", email AS ""Email"", role AS ""Role"",
                     is_locked AS ""IsLocked"", is_active AS ""IsActive"", failed_attempts AS ""FailedAttempts"",
                     last_login_at AS ""LastLoginAt"", created_at AS ""CreatedAt""
              FROM users
              WHERE is_active = true
                AND (@Roles::text[] IS NULL OR role = ANY(@Roles::text[]))
                AND (@Search::text IS NULL OR username ILIKE '%' || @Search || '%' OR email ILIKE '%' || @Search || '%')
                AND (@Status::text IS NULL
                     OR (@Status = 'Locked' AND is_locked = true)
                     OR (@Status = 'Active' AND is_locked = false))
                AND (@CreatedFrom::date IS NULL OR created_at >= @CreatedFrom::date)
                AND (@CreatedTo::date IS NULL OR created_at < (@CreatedTo::date + interval '1 day'))
              ORDER BY created_at DESC",
            new
            {
                filter.Roles,
                filter.Search,
                filter.Status,
                CreatedFrom = filter.CreatedFrom.HasValue ? filter.CreatedFrom.Value.ToString("yyyy-MM-dd") : null,
                CreatedTo = filter.CreatedTo.HasValue ? filter.CreatedTo.Value.ToString("yyyy-MM-dd") : null
            });
        return results.ToList();
    }

    public async Task<StaffStats> GetStaffStatsAsync(string[] roles)
    {
        using var conn = _factory.CreateConnection();
        var row = await conn.QuerySingleAsync(
            @"SELECT COUNT(*) AS total,
                     COUNT(*) FILTER (WHERE is_locked = false) AS active,
                     COUNT(*) FILTER (WHERE is_locked = true) AS locked
              FROM users WHERE role = ANY(@Roles::text[])",
            new { Roles = roles });
        return new StaffStats { Total = (int)row.total, Active = (int)row.active, Locked = (int)row.locked };
    }

    public async Task<IReadOnlyList<RemittanceLedgerItem>> GetRemittancesAsync()
    {
        // Sourced from bulk_payment_job_rows (which exist for every submitted row regardless
        // of outcome), not remittance_history (which only gets a row once a job is actually
        // processed) — otherwise rejected/expired jobs, whose rows never reach processing,
        // would be structurally invisible in this ledger no matter how the status filter is
        // set. The job's REJECTED/EXPIRED status overrides the row's own stuck-at-QUEUED
        // status so the real outcome shows up instead.
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<RemittanceLedgerItem>(
            @"SELECT r.id AS ""Id"", r.job_id AS ""JobId"", u.username AS ""Username"",
                     r.beneficiary_name AS ""BeneficiaryName"",
                     CASE WHEN j.status IN ('REJECTED', 'EXPIRED') THEN j.status ELSE r.status END AS ""Status"",
                     r.amount AS ""Amount"", r.currency AS ""Currency"", r.charges AS ""Charges"",
                     rh.core_banking_reference AS ""CoreBankingReference"",
                     rh.settlement_reference AS ""SettlementReference"",
                     pa.rejection_reason AS ""RejectionReason"",
                     COALESCE(r.processed_at, j.created_at) AS ""AttemptedAt""
              FROM bulk_payment_job_rows r
              JOIN bulk_payment_jobs j ON j.id = r.job_id
              JOIN users u ON u.id = j.user_id
              LEFT JOIN remittance_history rh ON rh.row_id = r.id
              LEFT JOIN payment_approvals pa ON pa.job_id = j.id
              ORDER BY COALESCE(r.processed_at, j.created_at) DESC");
        return results.ToList();
    }

    public async Task<IReadOnlyList<string>> GetAllActiveUserEmailsAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<string>("SELECT email FROM users WHERE is_active = true");
        return results.ToList();
    }

    public async Task DeleteUserAsync(Guid userId)
    {
        // Soft delete: audit_log/sessions/otp_codes/password_history all reference users(id)
        // without cascade (deliberately — wiping a user's audit trail on deletion would be a
        // compliance problem for a bank), so a hard DELETE fails via FK violation for any
        // account with real activity. Deactivating (and excluding from GetUsersAsync) gives
        // the same "removed from the list" UX without destroying history.
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET is_active = false, is_locked = true WHERE id = @UserId", new { UserId = userId });
    }
}
