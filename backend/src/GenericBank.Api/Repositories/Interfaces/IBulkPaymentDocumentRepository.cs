using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Repositories.Interfaces;

public interface IBulkPaymentDocumentRepository
{
    Task<Guid> InsertAsync(BulkPaymentDocument document);
    Task<IReadOnlyList<BulkPaymentDocument>> GetByJobIdAsync(Guid jobId);
    Task<BulkPaymentDocument?> GetByIdAsync(Guid documentId);
    Task<IReadOnlyList<DocumentListItem>> GetAllAsync();
    Task UpdateVerificationAsync(
        Guid documentId, string status, int? matchScore, string? matchReasoning, string? fabricationNote,
        string? extractedBeneficiaryName = null, string? extractedAmount = null);
}
