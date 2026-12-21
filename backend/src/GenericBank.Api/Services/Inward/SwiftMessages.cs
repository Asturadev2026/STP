using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GenericBank.Api.Services.Inward;

public record ParsedCover(string? CoverReference, string RelatedReference, decimal Amount, string Currency, DateOnly ValueDate);

/// <summary>
/// Builds and parses the mock MT103 / MT910 / MT942 texts. Deliberately simplified (a small
/// subset of real SWIFT tags) — enough for the demo to be parsed back reliably after a user
/// edits a message. Plain string handling only; no external service.
/// </summary>
public static class SwiftMessages
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string FormatAmount(decimal amount) => amount.ToString("0.00", Inv).Replace('.', ',');
    public static string FormatDate(DateOnly d) => d.ToString("yyMMdd", Inv);

    public static string BuildMt103(string reference, DateOnly valueDate, string currency, decimal amount,
        string senderName, string? senderCountry, string? senderBic, string beneficiaryAccount,
        string beneficiaryName, string? purpose, string charges, string ourBic)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{{1:F01{ourBic}0000000000}}{{2:I103{ourBic}N}}");
        sb.AppendLine($":20:{reference}");
        sb.AppendLine(":23B:CRED");
        sb.AppendLine($":32A:{FormatDate(valueDate)}{currency}{FormatAmount(amount)}");
        sb.AppendLine($":50K:{senderName}");
        if (!string.IsNullOrWhiteSpace(senderCountry)) sb.AppendLine($"{senderCountry}");
        if (!string.IsNullOrWhiteSpace(senderBic)) sb.AppendLine($":52A:{senderBic}");
        sb.AppendLine($":59:/{beneficiaryAccount}");
        sb.AppendLine(beneficiaryName);
        if (!string.IsNullOrWhiteSpace(purpose)) sb.AppendLine($":70:{purpose}");
        sb.Append($":71A:{charges}");
        return sb.ToString();
    }

    public static string BuildMt910(string coverRef, string relatedRef, DateOnly valueDate, string currency,
        decimal amount, string nostroAccount, string? orderingBic)
    {
        var sb = new StringBuilder();
        sb.AppendLine($":20:{coverRef}");
        sb.AppendLine($":21:{relatedRef}");
        sb.AppendLine($":25:{nostroAccount}");
        sb.AppendLine($":13D:{DateTime.UtcNow:yyMMddHHmm}+0000");
        sb.AppendLine($":32A:{FormatDate(valueDate)}{currency}{FormatAmount(amount)}");
        sb.Append($":52A:{orderingBic ?? "CORRESPXXX"}");
        return sb.ToString();
    }

    /// <summary>One MT942 = one account, one currency, several :61: statement lines.</summary>
    public static string BuildMt942(string statementRef, string nostroAccount, string currency,
        IEnumerable<(string Reference, DateOnly ValueDate, decimal Amount)> lines)
    {
        var sb = new StringBuilder();
        sb.AppendLine($":20:{statementRef}");
        sb.AppendLine($":25:{nostroAccount}");
        sb.AppendLine(":28C:1/1");
        sb.AppendLine($":34F:{currency}0,");
        sb.AppendLine($":13D:{DateTime.UtcNow:yyMMddHHmm}+0000");
        var n = 1;
        foreach (var (reference, valueDate, amount) in lines)
            sb.AppendLine($":61:{FormatDate(valueDate)}C{FormatAmount(amount)}NTRF{reference}//CVR{n++:000}");
        sb.Append(":62F:END");
        return sb.ToString();
    }

    private static string? Tag(string text, string tag)
    {
        var m = Regex.Match(text, $@"^:{tag}:(.*)$", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static bool TryParse32A(string? v, out DateOnly date, out string currency, out decimal amount)
    {
        date = default; currency = ""; amount = 0;
        if (v is null) return false;
        var m = Regex.Match(v, @"^(\d{6})([A-Z]{3})([\d,\.]+)$");
        if (!m.Success) return false;
        if (!DateOnly.TryParseExact(m.Groups[1].Value, "yyMMdd", Inv, DateTimeStyles.None, out date)) return false;
        currency = m.Groups[2].Value;
        return decimal.TryParse(m.Groups[3].Value.Replace(',', '.'), NumberStyles.Number, Inv, out amount);
    }

    public static (bool Ok, string Error, ParsedCover? Cover) ParseMt910(string text)
    {
        var rel = Tag(text, "21");
        if (string.IsNullOrWhiteSpace(rel)) return (false, "Missing :21: (related reference).", null);
        if (!TryParse32A(Tag(text, "32A"), out var date, out var cur, out var amt))
            return (false, "Missing or invalid :32A: (expected YYMMDD + currency + amount, e.g. 261221USD1000,00).", null);
        return (true, "", new ParsedCover(Tag(text, "20"), rel, amt, cur, date));
    }

    public static (bool Ok, string Error, List<ParsedCover> Lines) ParseMt942(string text)
    {
        var f34 = Tag(text, "34F");
        var curMatch = f34 is null ? null : Regex.Match(f34, @"^([A-Z]{3})");
        if (curMatch is null || !curMatch.Success) return (false, "Missing or invalid :34F: (currency).", new());
        var currency = curMatch.Groups[1].Value;

        var lines = new List<ParsedCover>();
        foreach (Match m in Regex.Matches(text, @"^:61:(\d{6})(?:\d{4})?(C|D|RC|RD)([\d,\.]+)N[A-Z]{3}([^/\r\n]*)//([^\r\n]*)$", RegexOptions.Multiline))
        {
            if (m.Groups[2].Value != "C") continue; // only credits are cover for inward payments
            if (!DateOnly.TryParseExact(m.Groups[1].Value, "yyMMdd", Inv, DateTimeStyles.None, out var date))
                return (false, $"Invalid date in :61: line '{m.Value}'.", new());
            if (!decimal.TryParse(m.Groups[3].Value.Replace(',', '.'), NumberStyles.Number, Inv, out var amt))
                return (false, $"Invalid amount in :61: line '{m.Value}'.", new());
            lines.Add(new ParsedCover(m.Groups[5].Value.Trim(), m.Groups[4].Value.Trim(), amt, currency, date));
        }
        if (lines.Count == 0) return (false, "No credit :61: lines found.", new());
        return (true, "", lines);
    }
}
