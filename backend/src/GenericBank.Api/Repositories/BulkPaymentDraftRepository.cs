using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class BulkPaymentDraftRepository : IBulkPaymentDraftRepository
{
    private readonly IDbConnectionFactory _factory;

    public BulkPaymentDraftRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<string?> GetDraftAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<string?>(
            "SELECT payload::text FROM bulk_payment_drafts WHERE user_id = @UserId AND expires_at > now()",
            new { UserId = userId });
    }

    public async Task SaveDraftAsync(Guid userId, string payloadJson)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO bulk_payment_drafts (user_id, payload, updated_at, expires_at)
              VALUES (@UserId, @Payload::jsonb, now(), now() + interval '7 days')
              ON CONFLICT (user_id) DO UPDATE SET
                payload = EXCLUDED.payload, updated_at = now(), expires_at = now() + interval '7 days'",
            new { UserId = userId, Payload = payloadJson });
    }

    public async Task DeleteDraftAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM bulk_payment_drafts WHERE user_id = @UserId", new { UserId = userId });
    }
}
