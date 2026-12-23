namespace GenericBank.Api.Services.Compliance;

public class WatchlistEntry
{
    public string WcRef { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string Category { get; set; } = "";
    public string ListSource { get; set; } = "";
    public string? Country { get; set; }
    public string[] Aliases { get; set; } = Array.Empty<string>();
    public string? DobOrReg { get; set; }
    public DateTime? ListedDate { get; set; }
    public int RiskScore { get; set; }
    public string? Summary { get; set; }
    public bool IsActive { get; set; } = true;
}

public class AmlRule
{
    public string RuleCode { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string Severity { get; set; } = "";
    public string? Description { get; set; }
    public int Score { get; set; }
    public string? Regulation { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CountryRisk
{
    public string CountryCode { get; set; } = "";
    public string CountryName { get; set; } = "";
    public string RiskRating { get; set; } = "";
    public int RiskScore { get; set; }
    public string? Rationale { get; set; }
}

public class DecisionCode
{
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string? Guidance { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public class BeneficiaryHistory
{
    public int SettledCount { get; set; }
    public int RecentCount { get; set; }
}

public class ScreeningRecord
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int RowIndex { get; set; }
    public string ScreenedName { get; set; } = "";
    public string? ScreenedCountry { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public string WcStatus { get; set; } = "NO_MATCH";
    public decimal WcTopScore { get; set; }
    public string WcMatches { get; set; } = "[]";
    public int AmlScore { get; set; }
    public string AmlBand { get; set; } = "LOW";
    public string AmlStatus { get; set; } = "CLEAR";
    public string Triggered { get; set; } = "[]";
    public DateTime ScreenedAt { get; set; }
}

public class ComplianceCase
{
    public Guid JobId { get; set; }
    public string Status { get; set; } = "OPEN";
    public int FlaggedRows { get; set; }
    public int TopScore { get; set; }
    public int WcHits { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? EscalatedAt { get; set; }
    public string? EscalatedByName { get; set; }
    public string? EscalationNote { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecidedByName { get; set; }
    public string? DecisionCode { get; set; }
    public string? DecisionReason { get; set; }
}

public class ComplianceCaseListItem
{
    public Guid JobId { get; set; }
    public string Status { get; set; } = "";
    public int FlaggedRows { get; set; }
    public int TopScore { get; set; }
    public int WcHits { get; set; }
    public DateTime OpenedAt { get; set; }
    public string Username { get; set; } = "";
    public string Currency { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public int TotalRows { get; set; }
    public string JobStatus { get; set; } = "";
    public DateTime? DecidedAt { get; set; }
    public string? DecisionCode { get; set; }
}

public class ComplianceStats
{
    public int Open { get; set; }
    public int Escalated { get; set; }
    public int Approved { get; set; }
    public int Rejected { get; set; }
    public int Screened { get; set; }
    public int Flagged { get; set; }
    public int WatchlistHits { get; set; }
}

public record ScreenRowInput(int RowIndex, string Name, string? Country, string Currency, decimal Amount, decimal AmountHome, string? PurposeCode);

public class RulebookAuditItem
{
    public Guid Id { get; set; }
    public string Entity { get; set; } = "";
    public string EntityKey { get; set; } = "";
    public string Action { get; set; } = "";
    public string? BeforeValue { get; set; }
    public string? AfterValue { get; set; }
    public string? ChangedByName { get; set; }
    public DateTime ChangedAt { get; set; }
}
