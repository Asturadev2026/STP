namespace GenericBank.Api.Repositories.Interfaces;

public class SystemConfigItem
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty; // raw JSON text
    public string? Description { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public interface ISystemConfigRepository
{
    Task<IReadOnlyList<SystemConfigItem>> GetAllAsync();
    Task<string?> GetValueAsync(string key);
    Task SetValueAsync(string key, string jsonValue, Guid updatedBy);
}
