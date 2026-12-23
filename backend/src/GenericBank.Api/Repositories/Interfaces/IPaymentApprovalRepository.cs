using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Repositories.Interfaces;

public class PendingApprovalListItem
{
    public Guid ApprovalId { get; set; }
    public Guid JobId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int RowCount { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string ComplianceStatus { get; set; } = "CLEAR";
    public int FlaggedRows { get; set; }
    public int TopScore { get; set; }
}

public interface IPaymentApprovalRepository
{
    Task<PaymentApproval?> GetByIdAsync(Guid approvalId);
    Task<PaymentApproval?> GetByJobIdAsync(Guid jobId);
    Task<IReadOnlyList<PendingApprovalListItem>> GetPendingAsync();
    Task<IReadOnlyList<PaymentApproval>> GetExpiredPendingAsync();
    Task DecideAsync(Guid approvalId, string status, Guid? decidedBy, string? rejectionReason);
    Task InsertAuditAsync(Guid approvalId, string action, Guid? actorId, string? notes);
}
