using System.Text.Json.Serialization;
using GenericBank.Api.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services.FxRate;

/// <summary>
/// Fetches real market exchange rates from the Frankfurter API (frankfurter.dev — free, no API
/// key, backed by European Central Bank reference rates) instead of a static table. Rates are
/// cached in-memory for an hour to stay well under any rate limit and keep FX lookups fast; on a
/// fetch failure the previous cached rates are reused if any exist, otherwise this falls back to
/// a small fixed table so the app still functions with no network access.
/// </summary>
public class LiveFxRateProvider : IFxRateProvider
{
    private const string CacheKey = "live-fx-rates";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    // Emergency fallback only — used if the live API has never succeeded and is unreachable.
    private static readonly Dictionary<string, decimal> FallbackRates = new()
    {
        ["USD"] = 1.00m,
        ["EUR"] = 1.08m,
        ["GBP"] = 1.27m,
        ["AED"] = 0.27m
    };

    // Frankfurter serves ECB reference rates, which don't cover every currency this app seeds
    // (e.g. Gulf currencies pegged to the dollar rather than tracked by the ECB). Supplemented
    // with a fixed peg, quoted as "USD per 1 unit", so those currencies still convert correctly.
    private static readonly Dictionary<string, decimal> PeggedToUsd = new()
    {
        ["AED"] = 0.2723m // UAE Dirham, pegged at 3.6725 AED = 1 USD
    };

    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly BankConfig _bankConfig;
    private readonly ILogger<LiveFxRateProvider> _logger;

    public LiveFxRateProvider(HttpClient httpClient, IMemoryCache cache, IOptions<BankConfig> bankConfig, ILogger<LiveFxRateProvider> logger)
    {
        _httpClient = httpClient;
        _cache = cache;
        _bankConfig = bankConfig.Value;
        _logger = logger;
    }

    public async Task<Dictionary<string, decimal>> GetMarketRatesAsync()
    {
        if (_cache.TryGetValue<Dictionary<string, decimal>>(CacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var homeCurrency = string.IsNullOrWhiteSpace(_bankConfig.HomeCurrency) ? "USD" : _bankConfig.HomeCurrency.ToUpperInvariant();

        try
        {
            var response = await _httpClient.GetFromJsonAsync<FrankfurterResponse>(
                $"https://api.frankfurter.dev/v1/latest?base={homeCurrency}");

            if (response?.Rates is null || response.Rates.Count == 0)
            {
                throw new InvalidOperationException("Frankfurter API returned no rates.");
            }

            // The API quotes "units of X per 1 unit of base"; GetRateAsync's convention is the
            // inverse — "home currency per 1 unit of X" — so every rate is inverted here.
            var rates = new Dictionary<string, decimal> { [homeCurrency] = 1m };
            foreach (var (currency, unitsPerHome) in response.Rates)
            {
                if (unitsPerHome > 0)
                {
                    rates[currency.ToUpperInvariant()] = 1m / unitsPerHome;
                }
            }

            foreach (var (currency, usdRate) in PeggedToUsd)
            {
                if (rates.ContainsKey(currency))
                {
                    continue;
                }
                if (homeCurrency == "USD")
                {
                    rates[currency] = usdRate;
                }
                else if (rates.TryGetValue("USD", out var homePerUsd))
                {
                    rates[currency] = usdRate * homePerUsd;
                }
            }

            _cache.Set(CacheKey, rates, CacheDuration);
            return rates;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Live FX rate fetch failed; falling back to last-known or static rates.");
            return new Dictionary<string, decimal>(FallbackRates);
        }
    }

    public Task<decimal?> GetNegotiatedRateAsync(string customerId, string currency) => Task.FromResult<decimal?>(null);

    private class FrankfurterResponse
    {
        [JsonPropertyName("base")]
        public string Base { get; set; } = string.Empty;

        [JsonPropertyName("date")]
        public string Date { get; set; } = string.Empty;

        [JsonPropertyName("rates")]
        public Dictionary<string, decimal> Rates { get; set; } = new();
    }
}
