using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class SecurityLogRepository : ISecurityLogRepository
{
    private readonly IDbConnectionFactory _factory;

    public SecurityLogRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<AuditLogItem>> GetLogsAsync(AuditLogFilter filter, int limit = 500)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<AuditLogItem>(
            @"SELECT a.id AS ""Id"", a.user_id AS ""UserId"", u.username AS ""Username"", a.action AS ""Action"",
                     a.action_status AS ""ActionStatus"", a.ip_address::text AS ""IpAddress"", a.details::text AS ""Details"",
                     a.created_at AS ""CreatedAt""
              FROM audit_log a
              LEFT JOIN users u ON u.id = a.user_id
              WHERE (@Username::text IS NULL OR u.username ILIKE '%' || @Username || '%')
                AND (@Action::text IS NULL OR a.action = @Action)
                AND (@Status::text IS NULL OR a.action_status = @Status)
                AND (@DateFrom::date IS NULL OR a.created_at >= @DateFrom::date)
                AND (@DateTo::date IS NULL OR a.created_at < (@DateTo::date + interval '1 day'))
                AND (@TodayOnly = false OR a.created_at >= current_date)
              ORDER BY a.created_at DESC LIMIT @Limit",
            new
            {
                filter.Username,
                filter.Action,
                filter.Status,
                DateFrom = filter.DateFrom.HasValue ? filter.DateFrom.Value.ToString("yyyy-MM-dd") : null,
                DateTo = filter.DateTo.HasValue ? filter.DateTo.Value.ToString("yyyy-MM-dd") : null,
                filter.TodayOnly,
                Limit = limit
            });
        return results.ToList();
    }
}
