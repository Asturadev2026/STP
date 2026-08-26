using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class SystemConfigRepository : ISystemConfigRepository
{
    private readonly IDbConnectionFactory _factory;

    public SystemConfigRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<SystemConfigItem>> GetAllAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<SystemConfigItem>(
            @"SELECT key AS ""Key"", value::text AS ""Value"", description AS ""Description"", updated_at AS ""UpdatedAt""
              FROM system_config ORDER BY key");
        return results.ToList();
    }

    public async Task<string?> GetValueAsync(string key)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<string?>(
            "SELECT value::text FROM system_config WHERE key = @Key", new { Key = key });
    }

    public async Task SetValueAsync(string key, string jsonValue, Guid updatedBy)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO system_config (key, value, updated_by, updated_at)
              VALUES (@Key, @Value::jsonb, @UpdatedBy, now())
              ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value, updated_by = EXCLUDED.updated_by, updated_at = now()",
            new { Key = key, Value = jsonValue, UpdatedBy = updatedBy });
    }
}
