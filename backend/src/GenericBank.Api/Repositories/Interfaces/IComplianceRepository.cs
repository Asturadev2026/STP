using GenericBank.Api.Services.Compliance;

namespace GenericBank.Api.Repositories.Interfaces;

public interface IComplianceRepository
{
    Task<IReadOnlyList<WatchlistEntry>> GetWatchlistAsync();
    Task<IReadOnlyList<AmlRule>> GetRulesAsync();
    Task<IReadOnlyList<CountryRisk>> GetCountryRisksAsync();
    Task<IReadOnlyList<DecisionCode>> GetDecisionCodesAsync();
    Task<BeneficiaryHistory> GetBeneficiaryHistoryAsync(Guid userId, string beneficiaryName, Guid excludeJobId);
    Task<decimal?> GetAverageSettledAsync(Guid userId);
    Task SaveScreeningAsync(Guid jobId, IReadOnlyList<ScreeningRecord> screenings, ComplianceCase? openCase);
    Task<IReadOnlyList<ScreeningRecord>> GetScreeningsAsync(Guid jobId);
    Task<ComplianceCase?> GetCaseAsync(Guid jobId);
    Task<IReadOnlyList<ComplianceCaseListItem>> ListCasesAsync(string? status);
    Task<ComplianceStats> GetStatsAsync();
    Task<bool> EscalateAsync(Guid jobId, Guid userId, string note);
    Task<bool> DecideAsync(Guid jobId, string newStatus, Guid userId, string decisionCode, string reason);
}
