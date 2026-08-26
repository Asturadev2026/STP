namespace GenericBank.Api.Services.FxRate;

public class FxRateService : IFxRateService
{
    private readonly IFxRateProvider _provider;

    public FxRateService(IFxRateProvider provider)
    {
        _provider = provider;
    }

    public Task<Dictionary<string, decimal>> GetAllRatesAsync() => _provider.GetMarketRatesAsync();

    public async Task<decimal?> GetRateAsync(string customerId, string fromCurrency, string toCurrency)
    {
        if (string.Equals(fromCurrency, toCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        var negotiated = await _provider.GetNegotiatedRateAsync(customerId, toCurrency);
        if (negotiated is not null)
        {
            return negotiated;
        }

        var rates = await _provider.GetMarketRatesAsync();
        if (!rates.TryGetValue(fromCurrency, out var fromRate) || !rates.TryGetValue(toCurrency, out var toRate))
        {
            return null;
        }

        // Rates are quoted as "home currency per 1 unit of currency", so routing via
        // home currency (direct or reverse) is implicit in this division.
        return fromRate / toRate;
    }
}
