namespace GenericBank.Api.Services.Aml;

/// <summary>
/// Rule-based mock: flags a small config-driven denylist of countries as high risk.
/// This runs live and inline on every submission (unlike the reference system this
/// app generalizes from, where the AML check existed in code but was hardcoded disabled).
/// </summary>
public class MockAmlProvider : IAmlProvider
{
    private static readonly HashSet<string> DenylistedCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        "KP", "IR", "SY"
    };

    public Task<AmlRiskResult> CheckRiskAsync(string customerId, string beneficiaryName, string? countryCode, string? purposeCode)
    {
        if (countryCode is not null && DenylistedCountries.Contains(countryCode))
        {
            return Task.FromResult(new AmlRiskResult(true, $"Beneficiary country '{countryCode}' is on the sanctions denylist."));
        }

        return Task.FromResult(new AmlRiskResult(false, "No risk indicators found."));
    }
}
