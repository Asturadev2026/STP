namespace GenericBank.Api.Services.DocumentStorage;

/// <summary>
/// Abstracts where uploaded bulk-payment supporting documents actually live. Only a
/// `storage_key` pointer is ever kept in Postgres (`bulk_payment_documents.storage_key`) — the
/// bytes themselves live wherever this interface's implementation puts them. Swappable via DI
/// for a real deployment (e.g. an S3-compatible adapter) without touching any calling code.
/// </summary>
public interface IDocumentStore
{
    Task SaveAsync(string storageKey, Stream content);
    Task<Stream?> OpenReadAsync(string storageKey);
}
