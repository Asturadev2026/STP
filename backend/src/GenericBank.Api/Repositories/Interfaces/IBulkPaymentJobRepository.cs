using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Repositories.Interfaces;

public interface IBulkPaymentJobRepository
{
    Task<Guid> CreateJobAsync(BulkPaymentJob job);
    Task CreateJobRowsAsync(Guid jobId, IReadOnlyList<BulkPaymentJobRow> rows);
    Task<Guid> CreateApprovalAsync(Guid jobId, DateTimeOffset expiresAt);
    Task<BulkPaymentJob?> GetJobByIdAsync(Guid jobId);
    Task<IReadOnlyList<BulkPaymentJob>> GetJobsByUserAsync(Guid userId);
    Task<IReadOnlyList<BulkPaymentJobRow>> GetJobRowsAsync(Guid jobId);
    Task<IReadOnlyList<BulkPaymentJobRow>> GetQueuedRowsAsync(Guid jobId);
    Task UpdateJobStatusAsync(Guid jobId, string status, string? errorMessage = null);
    Task<IReadOnlyList<Guid>> GetStuckProcessingJobIdsAsync();

    Task MarkRowSuccessAsync(Guid rowId, decimal fxRate, decimal charges, Guid remittanceId);
    Task MarkRowFailedAsync(Guid rowId, string errorMessage);
    Task IncrementJobCountersAsync(Guid jobId, bool success);
    Task<Guid> InsertRemittanceHistoryAsync(Guid jobId, Guid rowId, string status, string? coreBankingReference,
        string? settlementReference, decimal amount, string currency, decimal? fxRate, decimal? charges, string? errorMessage);
}
