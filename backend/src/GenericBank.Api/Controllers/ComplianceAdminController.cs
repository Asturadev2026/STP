using System.Security.Claims;
using System.Text.Json;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Compliance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

public record RuleUpdateRequest(int Score, bool IsActive);
public record CountryRequest(string CountryName, string RiskRating, int RiskScore, string? Rationale);
public record WatchlistRequest(string EntityName, string EntityType, string Category, string ListSource, string? Country,
    List<string>? Aliases, string? DobOrReg, string? ListedDate, int RiskScore, string? Summary, bool IsActive = true);
public record DecisionCodeRequest(string? Code, string Label, string Outcome, string? Guidance, bool IsActive = true, int SortOrder = 100);
public record SettingsRequest(decimal ReportingThreshold, decimal NameConfirmedScore, decimal NamePotentialScore);

/// <summary>Admin-managed compliance rulebook. Changes apply to payments submitted afterwards;
/// payments already screened keep their original result.</summary>
[ApiController]
[Route("api/compliance-admin")]
[Authorize(Roles = UserRoles.Admin)]
public class ComplianceAdminController : ControllerBase
{
    private static readonly string[] Ratings = { "LOW", "MEDIUM", "HIGH", "PROHIBITED" };
    private static readonly string[] Categories = { "SANCTION", "PEP", "ADVERSE_MEDIA", "LAW_ENFORCEMENT", "SOE", "REG_ENFORCEMENT" };
    private static readonly string[] EntityTypes = { "INDIVIDUAL", "ENTITY", "VESSEL" };
    private static readonly string[] Entities = { "AML_RULE", "COUNTRY", "WATCHLIST", "SETTING", "DECISION_CODE" };

    private readonly IComplianceAdminRepository _repo;
    private readonly ISystemConfigRepository _config;
    public ComplianceAdminController(IComplianceAdminRepository repo, ISystemConfigRepository config) { _repo = repo; _config = config; }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IActionResult Bad(string m) => BadRequest(new { success = false, message = m });
    private static bool Score(int s) => s is >= 0 and <= 200;

    // ---- AML rules ----
    [HttpGet("rules")] public async Task<IActionResult> Rules() => Ok(await _repo.GetRulesAsync());

    [HttpPut("rules/{code}")]
    public async Task<IActionResult> UpdateRule(string code, [FromBody] RuleUpdateRequest r)
    {
        var before = await _repo.GetRuleAsync(code);
        if (before is null) return NotFound();
        if (!Score(r.Score)) return Bad("Score must be between 0 and 200.");
        await _repo.UpdateRuleAsync(code, r.Score, r.IsActive);
        var action = before.IsActive != r.IsActive ? (r.IsActive ? "ENABLE" : "DISABLE") : "UPDATE";
        await _repo.AddAuditAsync("AML_RULE", code, action, new { before.Score, before.IsActive }, new { r.Score, r.IsActive }, UserId);
        return Ok(await _repo.GetRuleAsync(code));
    }

    // ---- Country risk ----
    [HttpGet("countries")] public async Task<IActionResult> Countries() => Ok(await _repo.GetCountriesAsync());

    [HttpPut("countries/{code}")]
    public async Task<IActionResult> UpsertCountry(string code, [FromBody] CountryRequest r)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length != 2 || !code.All(char.IsLetter)) return Bad("Country code must be 2 letters, for example MU.");
        if (string.IsNullOrWhiteSpace(r.CountryName)) return Bad("Country name is required.");
        var rating = (r.RiskRating ?? "").ToUpperInvariant();
        if (!Ratings.Contains(rating)) return Bad("Rating must be LOW, MEDIUM, HIGH or PROHIBITED.");
        if (!Score(r.RiskScore)) return Bad("Score must be between 0 and 200.");
        var before = await _repo.GetCountryAsync(code);
        var c = new CountryRisk { CountryCode = code, CountryName = r.CountryName.Trim(), RiskRating = rating, RiskScore = r.RiskScore, Rationale = r.Rationale?.Trim() };
        await _repo.UpsertCountryAsync(c);
        await _repo.AddAuditAsync("COUNTRY", code, before is null ? "CREATE" : "UPDATE", before, c, UserId);
        return Ok(c);
    }

    [HttpDelete("countries/{code}")]
    public async Task<IActionResult> DeleteCountry(string code)
    {
        code = code.ToUpperInvariant();
        var before = await _repo.GetCountryAsync(code);
        if (before is null) return NotFound();
        await _repo.DeleteCountryAsync(code);
        await _repo.AddAuditAsync("COUNTRY", code, "DELETE", before, null, UserId);
        return Ok(new { success = true, message = $"{before.CountryName} removed from the risk list." });
    }

    // ---- Watchlist ----
    [HttpGet("watchlist")] public async Task<IActionResult> Watchlist() => Ok(await _repo.GetWatchlistAsync());

    private (WatchlistEntry? Entry, string? Error) Build(string wcRef, WatchlistRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.EntityName)) return (null, "Name is required.");
        var type = (r.EntityType ?? "").ToUpperInvariant(); var cat = (r.Category ?? "").ToUpperInvariant();
        if (!EntityTypes.Contains(type)) return (null, "Type must be INDIVIDUAL, ENTITY or VESSEL.");
        if (!Categories.Contains(cat)) return (null, "Category is not valid.");
        if (string.IsNullOrWhiteSpace(r.ListSource)) return (null, "List source is required.");
        if (!Score(r.RiskScore)) return (null, "Risk score must be between 0 and 200.");
        DateTime? listed = null;
        if (!string.IsNullOrWhiteSpace(r.ListedDate))
        {
            if (!DateTime.TryParse(r.ListedDate, out var d)) return (null, "Listed date is not a valid date.");
            listed = d.Date;
        }
        var country = string.IsNullOrWhiteSpace(r.Country) ? null : r.Country.Trim().ToUpperInvariant();
        if (country is not null && country.Length != 2) return (null, "Country must be a 2-letter code, or empty.");
        return (new WatchlistEntry
        {
            WcRef = wcRef, EntityName = r.EntityName.Trim(), EntityType = type, Category = cat, ListSource = r.ListSource.Trim(), Country = country,
            Aliases = (r.Aliases ?? new()).Select(a => a.Trim()).Where(a => a.Length > 0).ToArray(),
            DobOrReg = r.DobOrReg?.Trim(), ListedDate = listed, RiskScore = r.RiskScore, Summary = r.Summary?.Trim(), IsActive = r.IsActive
        }, null);
    }

    [HttpPost("watchlist")]
    public async Task<IActionResult> CreateWatchlist([FromBody] WatchlistRequest r)
    {
        var (e, err) = Build($"WC-{Random.Shared.Next(3000000, 3999999)}", r);
        if (e is null) return Bad(err!);
        await _repo.UpsertWatchlistAsync(e);
        await _repo.AddAuditAsync("WATCHLIST", e.WcRef, "CREATE", null, e, UserId);
        return Ok(e);
    }

    [HttpPut("watchlist/{wcRef}")]
    public async Task<IActionResult> UpdateWatchlist(string wcRef, [FromBody] WatchlistRequest r)
    {
        var before = await _repo.GetWatchlistEntryAsync(wcRef);
        if (before is null) return NotFound();
        var (e, err) = Build(wcRef, r);
        if (e is null) return Bad(err!);
        await _repo.UpsertWatchlistAsync(e);
        var action = before.IsActive != e.IsActive ? (e.IsActive ? "ENABLE" : "DISABLE") : "UPDATE";
        await _repo.AddAuditAsync("WATCHLIST", wcRef, action, before, e, UserId);
        return Ok(e);
    }

    [HttpDelete("watchlist/{wcRef}")]
    public async Task<IActionResult> DeleteWatchlist(string wcRef)
    {
        var before = await _repo.GetWatchlistEntryAsync(wcRef);
        if (before is null) return NotFound();
        await _repo.DeleteWatchlistAsync(wcRef);
        await _repo.AddAuditAsync("WATCHLIST", wcRef, "DELETE", before, null, UserId);
        return Ok(new { success = true, message = $"{before.EntityName} removed from the watchlist." });
    }

    // ---- Settings ----
    private async Task<decimal> Num(string key, decimal fallback)
    {
        var raw = (await _config.GetValueAsync(key))?.Trim('"');
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings() => Ok(new
    {
        reporting_threshold = await Num("aml_reporting_threshold", 44000),
        name_confirmed_score = await Num("aml_name_confirmed_score", 92),
        name_potential_score = await Num("aml_name_potential_score", 78)
    });

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings([FromBody] SettingsRequest r)
    {
        if (r.ReportingThreshold <= 0 || r.ReportingThreshold > 100_000_000) return Bad("Reporting threshold must be greater than 0 and at most 100,000,000.");
        if (r.NameConfirmedScore is < 50 or > 100) return Bad("Confirmed match score must be between 50 and 100.");
        if (r.NamePotentialScore is < 30 or > 100) return Bad("Potential match score must be between 30 and 100.");
        if (r.NamePotentialScore >= r.NameConfirmedScore) return Bad("The potential match score must be lower than the confirmed match score.");
        var before = new { reporting_threshold = await Num("aml_reporting_threshold", 44000), name_confirmed_score = await Num("aml_name_confirmed_score", 92), name_potential_score = await Num("aml_name_potential_score", 78) };
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        await _config.SetValueAsync("aml_reporting_threshold", r.ReportingThreshold.ToString(inv), UserId);
        await _config.SetValueAsync("aml_name_confirmed_score", r.NameConfirmedScore.ToString(inv), UserId);
        await _config.SetValueAsync("aml_name_potential_score", r.NamePotentialScore.ToString(inv), UserId);
        await _repo.AddAuditAsync("SETTING", "aml_settings", "UPDATE", before,
            new { reporting_threshold = r.ReportingThreshold, name_confirmed_score = r.NameConfirmedScore, name_potential_score = r.NamePotentialScore }, UserId);
        return Ok(new { success = true, message = "Settings saved. They apply to payments submitted from now on." });
    }

    // ---- Reason codes ----
    [HttpGet("decision-codes")] public async Task<IActionResult> DecisionCodes() => Ok(await _repo.GetDecisionCodesAsync());

    [HttpPost("decision-codes")]
    public async Task<IActionResult> CreateCode([FromBody] DecisionCodeRequest r)
    {
        var code = (r.Code ?? "").Trim().ToUpperInvariant();
        var outcome = (r.Outcome ?? "").ToUpperInvariant();
        if (code.Length < 3 || code.Length > 12) return Bad("Code must be 3 to 12 characters, for example DR-A07.");
        if (outcome is not ("APPROVE" or "REJECT")) return Bad("Outcome must be APPROVE or REJECT.");
        if (string.IsNullOrWhiteSpace(r.Label)) return Bad("Label is required.");
        if (await _repo.GetDecisionCodeAsync(code) is not null) return Bad($"Code {code} already exists.");
        var c = new DecisionCode { Code = code, Label = r.Label.Trim(), Outcome = outcome, Guidance = r.Guidance?.Trim(), IsActive = r.IsActive, SortOrder = r.SortOrder };
        await _repo.UpsertDecisionCodeAsync(c);
        await _repo.AddAuditAsync("DECISION_CODE", code, "CREATE", null, c, UserId);
        return Ok(c);
    }

    [HttpPut("decision-codes/{code}")]
    public async Task<IActionResult> UpdateCode(string code, [FromBody] DecisionCodeRequest r)
    {
        var before = await _repo.GetDecisionCodeAsync(code);
        if (before is null) return NotFound();
        if (string.IsNullOrWhiteSpace(r.Label)) return Bad("Label is required.");
        // The outcome (approve/reject) of an existing code is fixed: changing it would rewrite what old decisions meant.
        var c = new DecisionCode { Code = code, Label = r.Label.Trim(), Outcome = before.Outcome, Guidance = r.Guidance?.Trim(), IsActive = r.IsActive, SortOrder = r.SortOrder };
        await _repo.UpsertDecisionCodeAsync(c);
        var action = before.IsActive != c.IsActive ? (c.IsActive ? "ENABLE" : "DISABLE") : "UPDATE";
        await _repo.AddAuditAsync("DECISION_CODE", code, action, before, c, UserId);
        return Ok(c);
    }

    [HttpDelete("decision-codes/{code}")]
    public async Task<IActionResult> DeleteCode(string code)
    {
        var before = await _repo.GetDecisionCodeAsync(code);
        if (before is null) return NotFound();
        if (await _repo.DecisionCodeInUseAsync(code))
        {
            // Past decisions reference it, so disable instead of deleting.
            var off = new DecisionCode { Code = code, Label = before.Label, Outcome = before.Outcome, Guidance = before.Guidance, IsActive = false, SortOrder = before.SortOrder };
            await _repo.UpsertDecisionCodeAsync(off);
            await _repo.AddAuditAsync("DECISION_CODE", code, "DISABLE", before, off, UserId);
            return Ok(new { success = true, message = $"{code} is used by past decisions, so it was disabled instead of deleted." });
        }
        await _repo.DeleteDecisionCodeAsync(code);
        await _repo.AddAuditAsync("DECISION_CODE", code, "DELETE", before, null, UserId);
        return Ok(new { success = true, message = $"{code} deleted." });
    }

    // ---- Change history ----
    [HttpGet("audit")]
    public async Task<IActionResult> Audit([FromQuery] string? entity, [FromQuery] int limit = 100)
    {
        var e = string.IsNullOrWhiteSpace(entity) ? null : entity.ToUpperInvariant();
        if (e is not null && !Entities.Contains(e)) return Bad("Unknown entity.");
        var items = await _repo.GetAuditAsync(e, Math.Clamp(limit, 1, 500));
        object? J(string? s) => s is null ? null : JsonSerializer.Deserialize<JsonElement>(s);
        return Ok(items.Select(a => new { a.Id, a.Entity, a.EntityKey, a.Action, before_value = J(a.BeforeValue), after_value = J(a.AfterValue), a.ChangedByName, a.ChangedAt }));
    }
}
