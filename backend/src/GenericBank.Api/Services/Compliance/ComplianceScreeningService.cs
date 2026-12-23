using System.Text.Json;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Services.Compliance;

public interface IComplianceScreeningService
{
    /// <summary>Screens every row of a freshly submitted payment. Never blocks: a flagged payment
    /// simply opens a case for the RM. Returns true if the payment was flagged.</summary>
    Task<bool> ScreenJobAsync(Guid jobId, Guid userId, IReadOnlyList<ScreenRowInput> rows);
}

public class ComplianceScreeningService : IComplianceScreeningService
{
    private const decimal DefaultThreshold = 44000m;
    private const double DefaultConfirmed = 92, DefaultPotential = 78;
    private const int BandMedium = 30, BandHigh = 60;

    private readonly IComplianceRepository _repo;
    private readonly ISystemConfigRepository _config;

    public ComplianceScreeningService(IComplianceRepository repo, ISystemConfigRepository config)
    {
        _repo = repo; _config = config;
    }

    private async Task<decimal> NumberAsync(string key, decimal fallback)
    {
        var raw = (await _config.GetValueAsync(key))?.Trim('"');
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
    }

    public async Task<bool> ScreenJobAsync(Guid jobId, Guid userId, IReadOnlyList<ScreenRowInput> rows)
    {
        var watchlist = await _repo.GetWatchlistAsync();
        var rules = (await _repo.GetRulesAsync()).ToDictionary(r => r.RuleCode);
        var countries = (await _repo.GetCountryRisksAsync()).ToDictionary(c => c.CountryCode, StringComparer.OrdinalIgnoreCase);
        var threshold = await NumberAsync("aml_reporting_threshold", DefaultThreshold);
        var confirmedAt = (double)await NumberAsync("aml_name_confirmed_score", (decimal)DefaultConfirmed);
        var potentialAt = (double)await NumberAsync("aml_name_potential_score", (decimal)DefaultPotential);
        var avg = await _repo.GetAverageSettledAsync(userId);

        var records = new List<ScreeningRecord>();
        foreach (var row in rows)
        {
            // ---- watchlist name screening ----
            var matches = new List<object>();
            double top = 0;
            WatchlistEntry? topEntry = null;
            foreach (var e in watchlist.Select(w => (Entry: w, Score: BestScore(row.Name, w))).Where(x => x.Score >= potentialAt).OrderByDescending(x => x.Score))
            {
                var adjusted = e.Score;
                if (!string.IsNullOrEmpty(row.Country) && !string.IsNullOrEmpty(e.Entry.Country))
                    adjusted = string.Equals(row.Country, e.Entry.Country, StringComparison.OrdinalIgnoreCase) ? Math.Min(100, e.Score + 3) : Math.Max(0, e.Score - 4);
                if (adjusted < potentialAt) continue;
                matches.Add(new
                {
                    wc_ref = e.Entry.WcRef, name = e.Entry.EntityName, entity_type = e.Entry.EntityType, category = e.Entry.Category,
                    list_source = e.Entry.ListSource, country = e.Entry.Country, dob_or_reg = e.Entry.DobOrReg,
                    listed_date = e.Entry.ListedDate?.ToString("yyyy-MM-dd"), summary = e.Entry.Summary, score = Math.Round(adjusted, 2)
                });
                if (adjusted > top) { top = adjusted; topEntry = e.Entry; }
            }
            var wcStatus = top >= confirmedAt ? "CONFIRMED_MATCH" : top >= potentialAt ? "POTENTIAL_MATCH" : "NO_MATCH";

            // ---- AML rules ----
            var triggered = new List<object>();
            int score = 0;
            void Fire(string code, string detail, int? overrideScore = null)
            {
                if (!rules.TryGetValue(code, out var r)) return;
                var s = overrideScore ?? r.Score;
                score += s;
                triggered.Add(new { rule_code = code, rule_name = r.RuleName, severity = r.Severity, score = s, regulation = r.Regulation, detail });
            }

            if (row.AmountHome > threshold)
                Fire("AML-001", $"{row.AmountHome:N2} (home currency equivalent) exceeds the reporting threshold of {threshold:N0}.");
            else if (row.AmountHome >= threshold * 0.95m)
                Fire("AML-002", $"{row.AmountHome:N2} sits at {row.AmountHome / threshold * 100:0.0}% of the reporting threshold, just below the trigger.");

            if (!string.IsNullOrEmpty(row.Country) && countries.TryGetValue(row.Country, out var cr) && cr.RiskRating is "HIGH" or "PROHIBITED")
                Fire("AML-003", $"{cr.CountryName} ({cr.CountryCode}) is rated {cr.RiskRating}: {cr.Rationale}.", cr.RiskScore);

            var hist = await _repo.GetBeneficiaryHistoryAsync(userId, row.Name, jobId);
            if (hist.SettledCount == 0) Fire("AML-004", $"No earlier settled payment from this customer to '{row.Name}'.");
            if (hist.RecentCount >= 3) Fire("AML-005", $"{hist.RecentCount} other payments to this beneficiary in the last 7 days.");

            if (row.AmountHome > 10000m && row.Amount % 10000m == 0)
                Fire("AML-009", $"Exactly round amount {row.Currency} {row.Amount:N2}.");

            if (avg is > 0 && row.Amount > avg * 3 && row.AmountHome > 10000m)
                Fire("AML-010", $"{row.Amount:N2} is {row.Amount / avg:0.0}x the customer's average settled payment ({avg:N2}).");

            if (string.Equals(row.PurposeCode, "OTHER", StringComparison.OrdinalIgnoreCase))
                Fire("AML-012", "Payment declared with the generic purpose OTHER.");

            // A watchlist hit is itself a risk factor.
            if (wcStatus != "NO_MATCH" && topEntry is not null)
            {
                var conf = wcStatus == "CONFIRMED_MATCH";
                var s = conf ? 60 : 25;
                score += s;
                triggered.Add(new
                {
                    rule_code = conf ? "WC-HIT" : "WC-POT", rule_name = conf ? "Watchlist confirmed match" : "Watchlist potential match",
                    severity = conf ? "HIGH" : "MEDIUM", score = s, regulation = "Sanctions / PEP screening obligation",
                    detail = $"{topEntry.WcRef} {topEntry.EntityName} ({topEntry.Category}, {topEntry.ListSource}) at {top:0.#}%."
                });
            }

            var band = score >= BandHigh ? "HIGH" : score >= BandMedium ? "MEDIUM" : "LOW";
            var amlStatus = score >= BandMedium || wcStatus != "NO_MATCH" ? "REVIEW" : "CLEAR";
            records.Add(new ScreeningRecord
            {
                JobId = jobId, RowIndex = row.RowIndex, ScreenedName = row.Name, ScreenedCountry = row.Country, Amount = row.Amount, Currency = row.Currency,
                WcStatus = wcStatus, WcTopScore = (decimal)Math.Round(top, 2), WcMatches = JsonSerializer.Serialize(matches),
                AmlScore = score, AmlBand = band, AmlStatus = amlStatus, Triggered = JsonSerializer.Serialize(triggered)
            });
        }

        var flagged = records.Where(r => r.AmlStatus != "CLEAR" || r.WcStatus != "NO_MATCH").ToList();
        ComplianceCase? openCase = flagged.Count == 0 ? null : new ComplianceCase
        {
            JobId = jobId, FlaggedRows = flagged.Count, TopScore = flagged.Max(r => r.AmlScore),
            WcHits = records.Count(r => r.WcStatus != "NO_MATCH")
        };
        await _repo.SaveScreeningAsync(jobId, records, openCase);
        return openCase is not null;
    }

    private static double BestScore(string name, WatchlistEntry w) =>
        new[] { w.EntityName }.Concat(w.Aliases).Max(n => NameScorer.Score(name, n));
}
