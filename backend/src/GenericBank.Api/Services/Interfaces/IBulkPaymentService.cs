using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Services.CoreBanking;

namespace GenericBank.Api.Services.Interfaces;

public interface IBulkPaymentService
{
    Task<IReadOnlyList<CustomerAccount>> GetAccountsAsync(string customerId);
    Task<Dictionary<string, decimal>> GetFxRatesAsync();
    Task<DropdownsResponse> GetDropdownsAsync();
    Task<SubmitBulkPaymentResponse> SubmitJobAsync(Guid userId, string customerId, string customerSegment, SubmitBulkPaymentRequest request);
    Task<JobStatusResponse?> GetStatusAsync(Guid jobId, Guid userId);
    Task<IReadOnlyList<BulkPaymentJob>> GetMyPaymentsAsync(Guid userId);
    Task<string?> GetDraftAsync(Guid userId);
    Task SaveDraftAsync(Guid userId, string payloadJson);
    Task DeleteDraftAsync(Guid userId);
}
