namespace GenericBank.Api.Repositories.Interfaces;

public class UserListItem
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
    public bool IsActive { get; set; }
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class UserListFilter
{
    public string[]? Roles { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; } // "Active" | "Locked" | null (all)
    public DateOnly? CreatedFrom { get; set; }
    public DateOnly? CreatedTo { get; set; }
}

public class StaffStats
{
    public int Total { get; set; }
    public int Active { get; set; }
    public int Locked { get; set; }
}

public class RemittanceLedgerItem
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string BeneficiaryName { get; set; } = string.Empty;

    /// <summary>Effective status: the job's REJECTED/EXPIRED overrides the row's own
    /// QUEUED/SUCCESS/FAILED — a rejected/expired job's rows never get processed, so their
    /// raw row status would otherwise just say "QUEUED" forever, hiding the real outcome.</summary>
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal? Charges { get; set; }
    public string? CoreBankingReference { get; set; }

    /// <summary>The settlement/UETR-style reference (same value used as the SWIFT message's
    /// :201: reference field) — this is what's shown to users as "Remittance ID".</summary>
    public string? SettlementReference { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
}

public interface IAdminRepository
{
    Task<IReadOnlyList<UserListItem>> GetUsersAsync(UserListFilter filter);
    Task<StaffStats> GetStaffStatsAsync(string[] roles);
    Task<IReadOnlyList<RemittanceLedgerItem>> GetRemittancesAsync();
    Task DeleteUserAsync(Guid userId);
    Task<IReadOnlyList<string>> GetAllActiveUserEmailsAsync();
}
