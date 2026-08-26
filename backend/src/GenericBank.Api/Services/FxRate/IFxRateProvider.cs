namespace GenericBank.Api.Services.FxRate;

public interface IFxRateProvider
{
    Task<Dictionary<string, decimal>> GetMarketRatesAsync();
    Task<decimal?> GetNegotiatedRateAsync(string customerId, string currency);
}
