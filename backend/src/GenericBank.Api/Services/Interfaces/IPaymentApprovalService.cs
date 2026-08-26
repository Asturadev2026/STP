using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Services.Interfaces;

public interface IPaymentApprovalService
{
    Task<IReadOnlyList<PendingApprovalListItem>> GetPendingAsync();
    Task<(BulkPaymentJob Job, IReadOnlyList<BulkPaymentJobRow> Rows, PaymentApproval Approval)?> GetDetailAsync(Guid jobId);
    Task<(bool Success, string Message)> ApproveAsync(Guid approvalId, Guid actorId);
    Task<(bool Success, string Message)> RejectAsync(Guid approvalId, Guid actorId, string reason);
}
