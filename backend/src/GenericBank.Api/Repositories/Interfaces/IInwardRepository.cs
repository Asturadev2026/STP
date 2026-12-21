namespace GenericBank.Api.Repositories.Interfaces;

public class InwardPayment
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public DateTime ValueDate { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string? SenderCountry { get; set; }
    public string? SenderBankBic { get; set; }
    public string BeneficiaryAccount { get; set; } = string.Empty;
    public string BeneficiaryName { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public string Charges { get; set; } = "OUR";
    public string Mt103Text { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CreditedAccountId { get; set; }
    public string? PostingRef { get; set; }
    public int? NameScore { get; set; }
    public string? NameReasons { get; set; }      // jsonb as text
    public string? CheckResults { get; set; }     // jsonb as text
    public string? ReviewReasons { get; set; }    // jsonb as text
    public string? DecidedByName { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class InwardCover
{
    public Guid Id { get; set; }
    public string MessageType { get; set; } = string.Empty;
    public string? CoverReference { get; set; }
    public string RelatedReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTime ValueDate { get; set; }
    public string RawText { get; set; } = string.Empty;
    public Guid? PaymentId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}

public class InwardEvent
{
    public long Id { get; set; }
    public string Event { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string Actor { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public class InwardAccountInfo
{
    public string AccountId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsFrozen { get; set; }
    public string? HolderName { get; set; }       // registered name of the linked customer user
    public bool HolderActive { get; set; }
}

public class InwardCustomerOption
{
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string CoreBankingCustomerId { get; set; } = string.Empty;
}

public interface IInwardRepository
{
    Task<Guid> InsertPaymentAsync(InwardPayment p, Guid? createdBy);
    Task<InwardPayment?> GetPaymentAsync(Guid id);
    Task<InwardPayment?> GetPaymentByReferenceAsync(string reference);
    Task<IReadOnlyList<InwardPayment>> ListPaymentsAsync(string? status);
    Task SetEvaluationAsync(Guid id, string status, string? checkResults, string? reviewReasons, int? nameScore, string? nameReasons);
    Task<bool> MarkCreditedAsync(Guid id, string accountId, string postingRef, Guid? decidedBy);
    Task<bool> MarkRejectedAsync(Guid id, Guid decidedBy, string reason);

    Task InsertCoverAsync(InwardCover c);
    Task<InwardCover?> GetLatestCoverAsync(Guid paymentId);
    Task<InwardCover?> GetUnmatchedCoverAsync(string reference);
    Task LinkCoverAsync(Guid coverId, Guid paymentId);

    Task AddEventAsync(Guid paymentId, string ev, string? details, string actor);
    Task<IReadOnlyList<InwardEvent>> GetEventsAsync(Guid paymentId);

    Task<InwardAccountInfo?> FindAccountAsync(string accountIdOrIban);
    Task<IReadOnlyList<InwardCustomerOption>> GetCustomerOptionsAsync();
}
