namespace GenericBank.Api.Services.FxRate;

public interface IFxRateService
{
    Task<Dictionary<string, decimal>> GetAllRatesAsync();

    /// <summary>Resolves a rate to convert 1 unit of <paramref name="fromCurrency"/> into <paramref name="toCurrency"/>,
    /// preferring a negotiated deal rate, then a direct market pair, then a reverse pair, then routing via home currency.</summary>
    Task<decimal?> GetRateAsync(string customerId, string fromCurrency, string toCurrency);
}
