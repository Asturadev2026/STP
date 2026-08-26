using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Repositories.Interfaces;

public class ChargeRuleFilter
{
    public string? Currency { get; set; }
    public string? CustomerSegment { get; set; }
    public string? ChargeOption { get; set; }
    public string? Status { get; set; } // "Active" | "Inactive" | null
}

public class ChargeHistoryItem
{
    public Guid Id { get; set; }
    public Guid? ChargeRuleId { get; set; }
    public string? Currency { get; set; }
    public string? CustomerSegment { get; set; }
    public string? ChangedByUsername { get; set; }
    public string? Breakdown { get; set; } // raw JSON text: { action, changedBy }
    public DateTimeOffset CreatedAt { get; set; }
}

public interface IChargeRepository
{
    Task<ChargeRule?> GetActiveRuleAsync(string currency, string customerSegment, string chargeOption);
    Task<IReadOnlyList<ChargeRule>> GetAllRulesAsync(ChargeRuleFilter? filter = null);
    Task<Guid> CreateRuleAsync(ChargeRule rule, Guid createdBy);
    Task DeactivateRuleAsync(Guid ruleId, Guid changedBy);
    Task<IReadOnlyList<ChargeHistoryItem>> GetHistoryAsync();
}
