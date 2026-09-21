namespace GenericBank.Api.DTOs.BulkPayment;

/// <summary>Row shape for the staff-wide "Documents" tab on the Remittances page — joins
/// each document with the submitting customer's username and the job's status/currency.</summary>
public class DocumentListItem
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string? ContentType { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public string JobStatus { get; set; } = string.Empty;
    public string JobCurrency { get; set; } = string.Empty;
    public string AiVerificationStatus { get; set; } = string.Empty;
    public int? AiMatchScore { get; set; }
    public string? AiMatchReasoning { get; set; }
    public string? AiFabricationNote { get; set; }
    public string? AiExtractedBeneficiaryName { get; set; }
    public string? AiExtractedAmount { get; set; }
}
