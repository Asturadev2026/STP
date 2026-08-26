namespace GenericBank.Api.Repositories.Interfaces;

public class AuditLogItem
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public string Action { get; set; } = string.Empty;
    public string ActionStatus { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class AuditLogFilter
{
    public string? Username { get; set; }
    public string? Action { get; set; }
    public string? Status { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public bool TodayOnly { get; set; }
}

public interface ISecurityLogRepository
{
    Task<IReadOnlyList<AuditLogItem>> GetLogsAsync(AuditLogFilter filter, int limit = 500);
}
