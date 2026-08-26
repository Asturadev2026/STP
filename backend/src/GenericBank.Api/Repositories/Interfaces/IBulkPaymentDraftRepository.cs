namespace GenericBank.Api.Repositories.Interfaces;

public interface IBulkPaymentDraftRepository
{
    Task<string?> GetDraftAsync(Guid userId);
    Task SaveDraftAsync(Guid userId, string payloadJson);
    Task DeleteDraftAsync(Guid userId);
}
