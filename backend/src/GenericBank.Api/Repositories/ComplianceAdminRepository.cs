using System.Text.Json;
using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Compliance;

namespace GenericBank.Api.Repositories;

public class ComplianceAdminRepository : IComplianceAdminRepository
{
    private readonly IDbConnectionFactory _factory;
    public ComplianceAdminRepository(IDbConnectionFactory factory) { _factory = factory; }

    private const string RuleCols = "rule_code, rule_name, severity, description, score, regulation, is_active";

    public async Task<IReadOnlyList<AmlRule>> GetRulesAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<AmlRule>($"SELECT {RuleCols} FROM compliance_aml_rules ORDER BY rule_code")).ToList();
    }
    public async Task<AmlRule?> GetRuleAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<AmlRule>($"SELECT {RuleCols} FROM compliance_aml_rules WHERE rule_code = @code", new { code });
    }
    public async Task UpdateRuleAsync(string code, int score, bool isActive)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("UPDATE compliance_aml_rules SET score = @score, is_active = @isActive WHERE rule_code = @code", new { code, score, isActive });
    }

    public async Task<IReadOnlyList<CountryRisk>> GetCountriesAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<CountryRisk>("SELECT country_code, country_name, risk_rating, risk_score, rationale FROM compliance_country_risk ORDER BY country_name")).ToList();
    }
    public async Task<CountryRisk?> GetCountryAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<CountryRisk>("SELECT country_code, country_name, risk_rating, risk_score, rationale FROM compliance_country_risk WHERE country_code = @code", new { code });
    }
    public async Task UpsertCountryAsync(CountryRisk c)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO compliance_country_risk (country_code, country_name, risk_rating, risk_score, rationale)
              VALUES (@CountryCode, @CountryName, @RiskRating, @RiskScore, @Rationale)
              ON CONFLICT (country_code) DO UPDATE SET country_name = @CountryName, risk_rating = @RiskRating, risk_score = @RiskScore, rationale = @Rationale", c);
    }
    public async Task DeleteCountryAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM compliance_country_risk WHERE country_code = @code", new { code });
    }

    private const string WlCols = "wc_ref, entity_name, entity_type, category, list_source, country, aliases, dob_or_reg, listed_date, risk_score, summary, is_active";
    public async Task<IReadOnlyList<WatchlistEntry>> GetWatchlistAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<WatchlistEntry>($"SELECT {WlCols} FROM compliance_watchlist ORDER BY category, entity_name")).ToList();
    }
    public async Task<WatchlistEntry?> GetWatchlistEntryAsync(string wcRef)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<WatchlistEntry>($"SELECT {WlCols} FROM compliance_watchlist WHERE wc_ref = @wcRef", new { wcRef });
    }
    public async Task UpsertWatchlistAsync(WatchlistEntry e)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO compliance_watchlist (wc_ref, entity_name, entity_type, category, list_source, country, aliases, dob_or_reg, listed_date, risk_score, summary, is_active)
              VALUES (@WcRef, @EntityName, @EntityType, @Category, @ListSource, @Country, @Aliases, @DobOrReg, @ListedDate, @RiskScore, @Summary, @IsActive)
              ON CONFLICT (wc_ref) DO UPDATE SET entity_name = @EntityName, entity_type = @EntityType, category = @Category, list_source = @ListSource,
                country = @Country, aliases = @Aliases, dob_or_reg = @DobOrReg, listed_date = @ListedDate, risk_score = @RiskScore, summary = @Summary, is_active = @IsActive", e);
    }
    public async Task DeleteWatchlistAsync(string wcRef)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM compliance_watchlist WHERE wc_ref = @wcRef", new { wcRef });
    }

    private const string DcCols = "code, label, outcome, guidance, is_active, sort_order";
    public async Task<IReadOnlyList<DecisionCode>> GetDecisionCodesAsync()
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<DecisionCode>($"SELECT {DcCols} FROM compliance_decision_codes ORDER BY outcome, sort_order, code")).ToList();
    }
    public async Task<DecisionCode?> GetDecisionCodeAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<DecisionCode>($"SELECT {DcCols} FROM compliance_decision_codes WHERE code = @code", new { code });
    }
    public async Task UpsertDecisionCodeAsync(DecisionCode c)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO compliance_decision_codes (code, label, outcome, guidance, is_active, sort_order)
              VALUES (@Code, @Label, @Outcome, @Guidance, @IsActive, @SortOrder)
              ON CONFLICT (code) DO UPDATE SET label = @Label, guidance = @Guidance, is_active = @IsActive, sort_order = @SortOrder", c);
    }
    public async Task<bool> DecisionCodeInUseAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM compliance_cases WHERE decision_code = @code)", new { code });
    }
    public async Task DeleteDecisionCodeAsync(string code)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM compliance_decision_codes WHERE code = @code", new { code });
    }

    public async Task AddAuditAsync(string entity, string key, string action, object? before, object? after, Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO compliance_rulebook_audit (entity, entity_key, action, before_value, after_value, changed_by)
              VALUES (@entity, @key, @action, @b::jsonb, @a::jsonb, @userId)",
            new { entity, key, action, b = before is null ? null : JsonSerializer.Serialize(before), a = after is null ? null : JsonSerializer.Serialize(after), userId });
    }

    public async Task<IReadOnlyList<RulebookAuditItem>> GetAuditAsync(string? entity, int limit)
    {
        using var conn = _factory.CreateConnection();
        return (await conn.QueryAsync<RulebookAuditItem>(
            @"SELECT a.id, a.entity, a.entity_key, a.action, a.before_value::text AS before_value, a.after_value::text AS after_value,
                     u.username AS changed_by_name, a.changed_at
              FROM compliance_rulebook_audit a LEFT JOIN users u ON u.id = a.changed_by
              WHERE (@entity IS NULL OR a.entity = @entity) ORDER BY a.changed_at DESC LIMIT @limit",
            new { entity, limit })).ToList();
    }
}
