using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class TransactionSecurityLogRepository : ITransactionSecurityLogRepository
{
    private readonly IDbConnectionFactory _factory;

    public TransactionSecurityLogRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<TransactionSecurityLogItem>> GetLogsAsync(TransactionSecurityLogFilter filter, int limit = 500)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<TransactionSecurityLogItem>(
            @"SELECT t.id AS ""Id"", u.username AS ""Username"", t.scorecard->>'status' AS ""Status"",
                     t.scorecard->>'password' AS ""Password"", t.scorecard->>'captcha' AS ""Captcha"",
                     t.scorecard->>'otp' AS ""Otp"", t.scorecard->>'security_question' AS ""SecurityQuestion"",
                     t.scorecard->>'device' AS ""Device"", t.scorecard->>'geo' AS ""Geo"", t.created_at AS ""CreatedAt""
              FROM transaction_security_log t
              LEFT JOIN users u ON u.id = t.user_id
              WHERE (@Username::text IS NULL OR u.username ILIKE '%' || @Username || '%')
                AND (@Status::text IS NULL OR t.scorecard->>'status' = @Status)
                AND (@DateFrom::date IS NULL OR t.created_at >= @DateFrom::date)
                AND (@DateTo::date IS NULL OR t.created_at < (@DateTo::date + interval '1 day'))
              ORDER BY t.created_at DESC LIMIT @Limit",
            new
            {
                filter.Username,
                filter.Status,
                DateFrom = filter.DateFrom.HasValue ? filter.DateFrom.Value.ToString("yyyy-MM-dd") : null,
                DateTo = filter.DateTo.HasValue ? filter.DateTo.Value.ToString("yyyy-MM-dd") : null,
                Limit = limit
            });
        return results.ToList();
    }
}
