using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class PaymentApprovalRepository : IPaymentApprovalRepository
{
    private readonly IDbConnectionFactory _factory;

    public PaymentApprovalRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<PaymentApproval?> GetByIdAsync(Guid approvalId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<PaymentApproval>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", status AS ""Status"", requested_at AS ""RequestedAt"",
                     expires_at AS ""ExpiresAt"", decided_by AS ""DecidedBy"", decided_at AS ""DecidedAt"",
                     rejection_reason AS ""RejectionReason""
              FROM payment_approvals WHERE id = @ApprovalId",
            new { ApprovalId = approvalId });
    }

    public async Task<PaymentApproval?> GetByJobIdAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<PaymentApproval>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", status AS ""Status"", requested_at AS ""RequestedAt"",
                     expires_at AS ""ExpiresAt"", decided_by AS ""DecidedBy"", decided_at AS ""DecidedAt"",
                     rejection_reason AS ""RejectionReason""
              FROM payment_approvals WHERE job_id = @JobId",
            new { JobId = jobId });
    }

    public async Task<IReadOnlyList<PendingApprovalListItem>> GetPendingAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<PendingApprovalListItem>(
            @"SELECT pa.id AS ""ApprovalId"", pa.job_id AS ""JobId"", u.username AS ""Username"",
                     j.currency AS ""Currency"", COALESCE(r.total_amount, 0) AS ""TotalAmount"",
                     j.total_rows AS ""RowCount"", pa.requested_at AS ""RequestedAt"", pa.expires_at AS ""ExpiresAt"",
                     j.compliance_status AS ""ComplianceStatus"", COALESCE(cc.flagged_rows, 0) AS ""FlaggedRows"",
                     COALESCE(cc.top_score, 0) AS ""TopScore""
              FROM payment_approvals pa
              JOIN bulk_payment_jobs j ON j.id = pa.job_id
              JOIN users u ON u.id = j.user_id
              LEFT JOIN compliance_cases cc ON cc.job_id = j.id
              LEFT JOIN (
                  SELECT job_id, SUM(COALESCE(held_amount, amount)) AS total_amount FROM bulk_payment_job_rows GROUP BY job_id
              ) r ON r.job_id = j.id
              WHERE pa.status = 'PENDING'
              ORDER BY pa.requested_at");
        return results.ToList();
    }

    public async Task<IReadOnlyList<PaymentApproval>> GetExpiredPendingAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<PaymentApproval>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", status AS ""Status"", requested_at AS ""RequestedAt"",
                     expires_at AS ""ExpiresAt"", decided_by AS ""DecidedBy"", decided_at AS ""DecidedAt"",
                     rejection_reason AS ""RejectionReason""
              FROM payment_approvals WHERE status = 'PENDING' AND expires_at < now()
                AND job_id NOT IN (SELECT job_id FROM compliance_cases WHERE status = 'ESCALATED')");
        return results.ToList();
    }

    public async Task DecideAsync(Guid approvalId, string status, Guid? decidedBy, string? rejectionReason)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE payment_approvals SET status = @Status, decided_by = @DecidedBy, decided_at = now(),
                rejection_reason = @RejectionReason WHERE id = @ApprovalId",
            new { ApprovalId = approvalId, Status = status, DecidedBy = decidedBy, RejectionReason = rejectionReason });
    }

    public async Task InsertAuditAsync(Guid approvalId, string action, Guid? actorId, string? notes)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO payment_approval_audit (approval_id, action, actor_id, notes)
              VALUES (@ApprovalId, @Action, @ActorId, @Notes)",
            new { ApprovalId = approvalId, Action = action, ActorId = actorId, Notes = notes });
    }
}
