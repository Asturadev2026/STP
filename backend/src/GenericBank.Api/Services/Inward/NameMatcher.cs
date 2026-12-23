using System.Globalization;
using System.Text;

namespace GenericBank.Api.Services.Inward;

public record NameMatchResult(int Score, List<string> Reasons);

public interface INameMatcher
{
    NameMatchResult Match(string instructedName, string registeredName);
}

/// <summary>
/// Fuzzy beneficiary-name comparison. Ignores case, accents, punctuation, titles and word
/// order; accepts initials ("K. Beeharry"); tolerates small spelling variants. Returns a 0-100
/// score plus human-readable reasons so a reviewer can see why it scored what it did.
/// </summary>
public class NameMatcher : INameMatcher
{
    private static readonly HashSet<string> Titles = new()
    {
        "mr", "mrs", "ms", "miss", "mx", "dr", "prof", "sir", "madam", "mme", "mlle", "hon", "shri", "smt", "sri"
    };

    private const double InitialScore = 0.92;
    private const double MinTokenSimilarity = 0.6;

    public NameMatchResult Match(string instructedName, string registeredName)
    {
        var reasons = new List<string>();
        var a = Tokenize(instructedName, reasons, "payment");
        var b = Tokenize(registeredName, reasons, "customer record");

        if (a.Count == 0 || b.Count == 0)
        {
            reasons.Add("A name is empty after removing titles and punctuation.");
            return new NameMatchResult(0, reasons);
        }

        // Greedy best-pair assignment so word order never matters.
        var pairs = new List<(int i, int j, double score, string kind)>();
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
            {
                var (s, kind) = TokenScore(a[i], b[j]);
                if (s > 0) pairs.Add((i, j, s, kind));
            }

        var usedA = new HashSet<int>();
        var usedB = new HashSet<int>();
        double total = 0;
        var matchedOrder = new List<(int i, int j)>();
        foreach (var p in pairs.OrderByDescending(p => p.score))
        {
            if (usedA.Contains(p.i) || usedB.Contains(p.j)) continue;
            usedA.Add(p.i); usedB.Add(p.j);
            total += p.score;
            matchedOrder.Add((p.i, p.j));
            reasons.Add(p.kind switch
            {
                "exact" => $"'{a[p.i]}' matches '{b[p.j]}' exactly.",
                "initial" => $"'{a[p.i]}' accepted as an initial of '{b[p.j]}'.",
                _ => $"'{a[p.i]}' is a close spelling of '{b[p.j]}' ({Math.Round(p.score * 100)}% similar)."
            });
        }

        for (var i = 0; i < a.Count; i++)
            if (!usedA.Contains(i)) reasons.Add($"'{a[i]}' from the payment has no match in the customer record.");
        for (var j = 0; j < b.Count; j++)
            if (!usedB.Contains(j)) reasons.Add($"'{b[j]}' in the customer record is not in the payment name.");

        var ordered = matchedOrder.OrderBy(m => m.i).Select(m => m.j).ToList();
        if (ordered.Count > 1 && !ordered.SequenceEqual(ordered.OrderBy(x => x)))
            reasons.Add("Word order differs (ignored).");

        var score = (int)Math.Round(total / Math.Max(a.Count, b.Count) * 100);
        return new NameMatchResult(Math.Clamp(score, 0, 100), reasons);
    }

    private static (double score, string kind) TokenScore(string x, string y)
    {
        if (x == y) return (1.0, "exact");
        if ((x.Length == 1 && y.StartsWith(x)) || (y.Length == 1 && x.StartsWith(y))) return (InitialScore, "initial");
        if (x.Length == 1 || y.Length == 1) return (0, "none");
        var dist = Levenshtein(x, y);
        var sim = 1.0 - (double)dist / Math.Max(x.Length, y.Length);
        return sim >= MinTokenSimilarity ? (sim, "close") : (0, "none");
    }

    private static List<string> Tokenize(string name, List<string> reasons, string source)
    {
        var folded = new StringBuilder();
        foreach (var ch in (name ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            folded.Append(char.IsLetter(ch) ? char.ToLowerInvariant(ch) : ' ');
        }
        var all = folded.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var removed = all.Where(t => Titles.Contains(t)).ToList();
        if (removed.Count > 0) reasons.Add($"Ignored title(s) in {source} name: {string.Join(", ", removed)}.");
        return all.Where(t => !Titles.Contains(t)).ToList();
    }

    private static int Levenshtein(string s, string t)
    {
        var d = new int[s.Length + 1, t.Length + 1];
        for (var i = 0; i <= s.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= t.Length; j++) d[0, j] = j;
        for (var i = 1; i <= s.Length; i++)
            for (var j = 1; j <= t.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (s[i - 1] == t[j - 1] ? 0 : 1));
        return d[s.Length, t.Length];
    }
}
