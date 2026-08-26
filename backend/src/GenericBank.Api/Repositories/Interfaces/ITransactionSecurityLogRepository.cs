namespace GenericBank.Api.Repositories.Interfaces;

public class TransactionSecurityLogItem
{
    public Guid Id { get; set; }
    public string? Username { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Password { get; set; }
    public string? Captcha { get; set; }
    public string? Otp { get; set; }
    public string? SecurityQuestion { get; set; }
    public string? Device { get; set; }
    public string? Geo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class TransactionSecurityLogFilter
{
    public string? Username { get; set; }
    public string? Status { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
}

public interface ITransactionSecurityLogRepository
{
    Task<IReadOnlyList<TransactionSecurityLogItem>> GetLogsAsync(TransactionSecurityLogFilter filter, int limit = 500);
}
