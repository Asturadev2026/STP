using System.ComponentModel.DataAnnotations;

namespace GenericBank.Api.DTOs.BulkPayment;

public record BulkPaymentRowInput(
    [Required] string BeneficiaryName,
    string? BeneficiaryAccountId,
    string? Iban,
    string? Bic,
    [Required] string Currency,
    [Required] decimal Amount,
    string? CountryCode,
    string? PurposeCode);

public record SubmitBulkPaymentRequest(
    [Required] string RemitterAccountId,
    [Required] string Currency,
    [Required][MinLength(1)] List<BulkPaymentRowInput> Rows);

public record SubmitBulkPaymentResponse(bool Success, string Message, Guid? JobId);

public record JobRowStatusResponse(
    int RowIndex,
    string Status,
    string BeneficiaryName,
    decimal Amount,
    decimal? Charges,
    string? RemittanceId,
    string? ErrorMessage);

public record JobStatusResponse(
    Guid JobId,
    string Status,
    int TotalRows,
    int ProcessedRows,
    int SuccessCount,
    int FailedCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    List<JobRowStatusResponse> Rows);

public record DropdownsResponse(
    List<CodeNameItem> Currencies,
    List<CodeNameItem> Countries,
    List<CodeNameItem> PurposeCodes);

public record CodeNameItem(string Code, string Name);

public record SaveDraftRequest(object Payload);
