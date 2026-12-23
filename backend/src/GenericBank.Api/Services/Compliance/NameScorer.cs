using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GenericBank.Api.Services.Compliance;

/// <summary>
/// Watchlist name similarity (0-100). Blends token overlap (catches re-ordering and dropped
/// legal suffixes like "Ltd"), best per-token character similarity (catches typos and
/// transliteration variants) and a whole-string sequence ratio. Distinct from the inward
/// remittance NameMatcher, which is tuned for personal names and initials.
/// </summary>
public static class NameScorer
{
    private static readonly HashSet<string> Generic = new()
    {
        "ltd","limited","llc","plc","inc","incorporated","gmbh","ag","sa","sas","sarl","bv","nv","pty","pte","co",
        "company","corp","corporation","fze","fzc","llp","lp","srl","spa","as","oy","ab","kk","kft","doo","dmcc",
        "holdings","group","trading","international","the","and","of",
        "mr","mrs","ms","miss","dr","prof","hon","sir","madam","rev","eng"
    };

    public static string Normalise(string? name)
    {
        var d = (name ?? "").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        var s = Regex.Replace(sb.ToString(), "[^A-Za-z0-9 ]+", " ").ToLowerInvariant();
        return Regex.Replace(s, "\\s+", " ").Trim();
    }

    private static List<string> Tokens(string? name)
    {
        var all = Normalise(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var kept = all.Where(t => !Generic.Contains(t)).ToList();
        return kept.Count > 0 ? kept : all;
    }

    public static double Score(string? candidate, string? target)
    {
        var a = Tokens(candidate); var b = Tokens(target);
        if (a.Count == 0 || b.Count == 0) return 0;

        var sa = a.ToHashSet(); var sb = b.ToHashSet();
        double overlap = (double)sa.Intersect(sb).Count() / sa.Union(sb).Count();

        var (shorter, longer) = a.Count <= b.Count ? (a, b) : (b, a);
        double charSim = shorter.Average(t => longer.Max(o => Ratio(t, o)));
        double seq = Ratio(string.Join(' ', a), string.Join(' ', b));
        return Math.Round(100 * (0.40 * overlap + 0.40 * charSim + 0.20 * seq), 2);
    }

    /// <summary>Ratcliff/Obershelp similarity (same measure as Python's SequenceMatcher.ratio).</summary>
    private static double Ratio(string x, string y)
    {
        if (x.Length == 0 && y.Length == 0) return 1;
        return 2.0 * Matching(x, 0, x.Length, y, 0, y.Length) / (x.Length + y.Length);
    }

    private static int Matching(string x, int xs, int xe, string y, int ys, int ye)
    {
        int best = 0, bi = 0, bj = 0;
        for (int i = xs; i < xe; i++)
            for (int j = ys; j < ye; j++)
            {
                int k = 0;
                while (i + k < xe && j + k < ye && x[i + k] == y[j + k]) k++;
                if (k > best) { best = k; bi = i; bj = j; }
            }
        if (best == 0) return 0;
        return best + Matching(x, xs, bi, y, ys, bj) + Matching(x, bi + best, xe, y, bj + best, ye);
    }
}
