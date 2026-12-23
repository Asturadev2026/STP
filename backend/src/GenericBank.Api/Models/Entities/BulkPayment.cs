namespace GenericBank.Api.Models.Entities;

public class BulkPaymentJob
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string RemitterAccountId { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int ProcessedRows { get; set; }
    public int SuccessCount { get; set; }
    public int FailedCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public string ComplianceStatus { get; set; } = "CLEAR";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public static class BulkPaymentJobStatus
{
    public const string AwaitingApproval = "AWAITING_APPROVAL";
    public const string Processing = "PROCESSING";
    public const string Completed = "COMPLETED";
    public const string Failed = "FAILED";
    public const string Rejected = "REJECTED";
    public const string Expired = "EXPIRED";
}

public class BulkPaymentJobRow
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int RowIndex { get; set; }
    public string Status { get; set; } = string.Empty;
    public string BeneficiaryName { get; set; } = string.Empty;
    public string? BeneficiaryAccountId { get; set; }
    public string? Iban { get; set; }
    public string? Bic { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    /// <summary>Amount actually held against the remitter account at submission time, in the
    /// remitter account's own currency — see BulkPaymentService.SubmitJobAsync. Null only for
    /// rows created before this column existed.</summary>
    public decimal? HeldAmount { get; set; }
    public decimal? FxRate { get; set; }
    public string? CountryCode { get; set; }
    public string? PurposeCode { get; set; }
    public decimal? Charges { get; set; }
    public string? IntermediaryBankName { get; set; }
    public string? IntermediaryBankBic { get; set; }
    public Guid? RemittanceId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
}

public static class BulkPaymentRowStatus
{
    public const string Queued = "QUEUED";
    public const string Success = "SUCCESS";
    public const string Failed = "FAILED";
}

public class PaymentApproval
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
}

public static class PaymentApprovalStatus
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Expired = "EXPIRED";
}

public class BulkPaymentDocument
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int? RowIndex { get; set; }
    public Guid? RemittanceId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string? ContentType { get; set; }
    public string StorageBackend { get; set; } = "local";
    public string StorageKey { get; set; } = string.Empty;
    public Guid? UploadedBy { get; set; }
    public DateTimeOffset UploadedAt { get; set; }

    public string AiVerificationStatus { get; set; } = DocumentVerificationStatus.Pending;
    public int? AiMatchScore { get; set; }
    public string? AiMatchReasoning { get; set; }
    public string? AiFabricationNote { get; set; }
    public string? AiExtractedBeneficiaryName { get; set; }
    public string? AiExtractedAmount { get; set; }
    public DateTimeOffset? AiVerifiedAt { get; set; }
}

public static class DocumentVerificationStatus
{
    public const string Pending = "PENDING";
    public const string Complete = "COMPLETE";
    public const string Failed = "FAILED";
    /// <summary>Not an image file — the vision model can't read it, so no score is attempted.</summary>
    public const string Skipped = "SKIPPED";
}

public class ChargeRule
{
    public Guid Id { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string CustomerSegment { get; set; } = string.Empty;
    public string ChargeOption { get; set; } = string.Empty;
    public decimal CommissionFixedAmount { get; set; }
    public decimal CommissionPct { get; set; }
    public decimal CommissionMinAmount { get; set; }
    public decimal? CommissionMaxAmount { get; set; }
    public decimal SwiftFeeAmount { get; set; }
    public decimal OverseasFeeFixed { get; set; }
    public decimal OverseasFeePct { get; set; }
    public decimal OverseasFeeMin { get; set; }
    public bool IsPercentage { get; set; }
    public bool IsActive { get; set; }
}
