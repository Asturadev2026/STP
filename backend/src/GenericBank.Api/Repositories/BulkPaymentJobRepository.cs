using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class BulkPaymentJobRepository : IBulkPaymentJobRepository
{
    private readonly IDbConnectionFactory _factory;

    public BulkPaymentJobRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<Guid> CreateJobAsync(BulkPaymentJob job)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO bulk_payment_jobs (user_id, remitter_account_id, currency, total_rows, status)
              VALUES (@UserId, @RemitterAccountId, @Currency, @TotalRows, @Status)
              RETURNING id",
            job);
    }

    public async Task CreateJobRowsAsync(Guid jobId, IReadOnlyList<BulkPaymentJobRow> rows)
    {
        // A single set-based insert via unnest() instead of one round-trip per row — for a
        // batch of N beneficiaries this used to be N sequential inserts to Neon; this is one.
        // The arrays are all built from the same stable `rows` list via separate .Select()
        // calls, so the i-th element of every array always corresponds to the same row —
        // column order in the VALUES-equivalent stays aligned across all eleven arrays.
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO bulk_payment_job_rows
                (job_id, row_index, status, beneficiary_name, beneficiary_account_id, iban, bic,
                 currency, amount, held_amount, country_code, purpose_code)
              SELECT @JobId, *
              FROM unnest(
                  @RowIndexes, @Statuses, @BeneficiaryNames, @BeneficiaryAccountIds, @Ibans, @Bics,
                  @Currencies, @Amounts, @HeldAmounts, @CountryCodes, @PurposeCodes
              ) AS t(row_index, status, beneficiary_name, beneficiary_account_id, iban, bic,
                     currency, amount, held_amount, country_code, purpose_code)",
            new
            {
                JobId = jobId,
                RowIndexes = rows.Select(r => r.RowIndex).ToArray(),
                Statuses = rows.Select(r => r.Status).ToArray(),
                BeneficiaryNames = rows.Select(r => r.BeneficiaryName).ToArray(),
                BeneficiaryAccountIds = rows.Select(r => r.BeneficiaryAccountId).ToArray(),
                Ibans = rows.Select(r => r.Iban).ToArray(),
                Bics = rows.Select(r => r.Bic).ToArray(),
                Currencies = rows.Select(r => r.Currency).ToArray(),
                Amounts = rows.Select(r => r.Amount).ToArray(),
                HeldAmounts = rows.Select(r => r.HeldAmount).ToArray(),
                CountryCodes = rows.Select(r => r.CountryCode).ToArray(),
                PurposeCodes = rows.Select(r => r.PurposeCode).ToArray()
            });
    }

    public async Task<Guid> CreateApprovalAsync(Guid jobId, DateTimeOffset expiresAt)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO payment_approvals (job_id, expires_at) VALUES (@JobId, @ExpiresAt) RETURNING id",
            new { JobId = jobId, ExpiresAt = expiresAt });
    }

    public async Task<BulkPaymentJob?> GetJobByIdAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<BulkPaymentJob>(
            @"SELECT id AS ""Id"", user_id AS ""UserId"", remitter_account_id AS ""RemitterAccountId"",
                     currency AS ""Currency"", total_rows AS ""TotalRows"", processed_rows AS ""ProcessedRows"",
                     success_count AS ""SuccessCount"", failed_count AS ""FailedCount"", status AS ""Status"",
                     error_message AS ""ErrorMessage"", compliance_status AS ""ComplianceStatus"", created_at AS ""CreatedAt"", completed_at AS ""CompletedAt""
              FROM bulk_payment_jobs WHERE id = @JobId",
            new { JobId = jobId });
    }

    public async Task<IReadOnlyList<BulkPaymentJob>> GetJobsByUserAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<BulkPaymentJob>(
            @"SELECT id AS ""Id"", user_id AS ""UserId"", remitter_account_id AS ""RemitterAccountId"",
                     currency AS ""Currency"", total_rows AS ""TotalRows"", processed_rows AS ""ProcessedRows"",
                     success_count AS ""SuccessCount"", failed_count AS ""FailedCount"", status AS ""Status"",
                     error_message AS ""ErrorMessage"", compliance_status AS ""ComplianceStatus"", created_at AS ""CreatedAt"", completed_at AS ""CompletedAt""
              FROM bulk_payment_jobs WHERE user_id = @UserId ORDER BY created_at DESC",
            new { UserId = userId });
        return results.ToList();
    }

    public async Task<IReadOnlyList<BulkPaymentJobRow>> GetJobRowsAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<BulkPaymentJobRow>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", row_index AS ""RowIndex"", status AS ""Status"",
                     beneficiary_name AS ""BeneficiaryName"", beneficiary_account_id AS ""BeneficiaryAccountId"",
                     iban AS ""Iban"", bic AS ""Bic"", currency AS ""Currency"", amount AS ""Amount"",
                     held_amount AS ""HeldAmount"",
                     fx_rate AS ""FxRate"", country_code AS ""CountryCode"", purpose_code AS ""PurposeCode"",
                     charges AS ""Charges"", intermediary_bank_name AS ""IntermediaryBankName"",
                     intermediary_bank_bic AS ""IntermediaryBankBic"", remittance_id AS ""RemittanceId"",
                     error_message AS ""ErrorMessage"", processed_at AS ""ProcessedAt""
              FROM bulk_payment_job_rows WHERE job_id = @JobId ORDER BY row_index",
            new { JobId = jobId });
        return results.ToList();
    }

    public async Task<IReadOnlyList<BulkPaymentJobRow>> GetQueuedRowsAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<BulkPaymentJobRow>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", row_index AS ""RowIndex"", status AS ""Status"",
                     beneficiary_name AS ""BeneficiaryName"", beneficiary_account_id AS ""BeneficiaryAccountId"",
                     iban AS ""Iban"", bic AS ""Bic"", currency AS ""Currency"", amount AS ""Amount"",
                     held_amount AS ""HeldAmount"",
                     fx_rate AS ""FxRate"", country_code AS ""CountryCode"", purpose_code AS ""PurposeCode"",
                     charges AS ""Charges"", intermediary_bank_name AS ""IntermediaryBankName"",
                     intermediary_bank_bic AS ""IntermediaryBankBic"", remittance_id AS ""RemittanceId"",
                     error_message AS ""ErrorMessage"", processed_at AS ""ProcessedAt""
              FROM bulk_payment_job_rows WHERE job_id = @JobId AND status = 'QUEUED' ORDER BY row_index",
            new { JobId = jobId });
        return results.ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetStuckProcessingJobIdsAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<Guid>(
            @"SELECT DISTINCT j.id FROM bulk_payment_jobs j
              JOIN bulk_payment_job_rows r ON r.job_id = j.id
              WHERE j.status = 'PROCESSING' AND r.status = 'QUEUED'
                AND j.created_at < now() - interval '2 minutes'");
        return results.ToList();
    }

    public async Task MarkRowSuccessAsync(Guid rowId, decimal fxRate, decimal charges, Guid remittanceId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE bulk_payment_job_rows SET status = 'SUCCESS', fx_rate = @FxRate, charges = @Charges,
                remittance_id = @RemittanceId, processed_at = now() WHERE id = @RowId",
            new { RowId = rowId, FxRate = fxRate, Charges = charges, RemittanceId = remittanceId });
    }

    public async Task MarkRowFailedAsync(Guid rowId, string errorMessage)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE bulk_payment_job_rows SET status = 'FAILED', error_message = @ErrorMessage, processed_at = now()
              WHERE id = @RowId",
            new { RowId = rowId, ErrorMessage = errorMessage });
    }

    public async Task IncrementJobCountersAsync(Guid jobId, bool success)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            success
                ? "UPDATE bulk_payment_jobs SET processed_rows = processed_rows + 1, success_count = success_count + 1 WHERE id = @JobId"
                : "UPDATE bulk_payment_jobs SET processed_rows = processed_rows + 1, failed_count = failed_count + 1 WHERE id = @JobId",
            new { JobId = jobId });
    }

    public async Task<Guid> InsertRemittanceHistoryAsync(Guid jobId, Guid rowId, string status, string? coreBankingReference,
        string? settlementReference, decimal amount, string currency, decimal? fxRate, decimal? charges, string? errorMessage)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO remittance_history
                (job_id, row_id, status, core_banking_reference, settlement_reference, amount, currency, fx_rate, charges, error_message, completed_at)
              VALUES
                (@JobId, @RowId, @Status, @CoreBankingReference, @SettlementReference, @Amount, @Currency, @FxRate, @Charges, @ErrorMessage, now())
              RETURNING id",
            new
            {
                JobId = jobId, RowId = rowId, Status = status, CoreBankingReference = coreBankingReference,
                SettlementReference = settlementReference, Amount = amount, Currency = currency,
                FxRate = fxRate, Charges = charges, ErrorMessage = errorMessage
            });
    }

    public async Task UpdateJobStatusAsync(Guid jobId, string status, string? errorMessage = null)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE bulk_payment_jobs SET status = @Status, error_message = @ErrorMessage,
                completed_at = CASE WHEN @Status IN ('COMPLETED','FAILED','REJECTED','EXPIRED') THEN now() ELSE completed_at END
              WHERE id = @JobId",
            new { JobId = jobId, Status = status, ErrorMessage = errorMessage });
    }
}
