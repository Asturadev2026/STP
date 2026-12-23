using GenericBank.Api.Services.Compliance;

namespace GenericBank.Api.Repositories.Interfaces;

public interface IComplianceAdminRepository
{
    Task<IReadOnlyList<AmlRule>> GetRulesAsync();
    Task<AmlRule?> GetRuleAsync(string code);
    Task UpdateRuleAsync(string code, int score, bool isActive);

    Task<IReadOnlyList<CountryRisk>> GetCountriesAsync();
    Task<CountryRisk?> GetCountryAsync(string code);
    Task UpsertCountryAsync(CountryRisk c);
    Task DeleteCountryAsync(string code);

    Task<IReadOnlyList<WatchlistEntry>> GetWatchlistAsync();
    Task<WatchlistEntry?> GetWatchlistEntryAsync(string wcRef);
    Task UpsertWatchlistAsync(WatchlistEntry e);
    Task DeleteWatchlistAsync(string wcRef);

    Task<IReadOnlyList<DecisionCode>> GetDecisionCodesAsync();
    Task<DecisionCode?> GetDecisionCodeAsync(string code);
    Task UpsertDecisionCodeAsync(DecisionCode c);
    Task<bool> DecisionCodeInUseAsync(string code);
    Task DeleteDecisionCodeAsync(string code);

    Task AddAuditAsync(string entity, string key, string action, object? before, object? after, Guid userId);
    Task<IReadOnlyList<RulebookAuditItem>> GetAuditAsync(string? entity, int limit);
}
