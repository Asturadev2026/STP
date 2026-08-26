namespace GenericBank.Api.Services.Security;

public record GeolocationInfo(string? Country, string? City, string? Isp);

public interface IIpGeolocationProvider
{
    Task<GeolocationInfo?> LookupAsync(string? ipAddress);
}

/// <summary>Default provider: does no external lookups, so the app runs with zero API keys required.</summary>
public class NoopIpGeolocationProvider : IIpGeolocationProvider
{
    public Task<GeolocationInfo?> LookupAsync(string? ipAddress) => Task.FromResult<GeolocationInfo?>(null);
}
