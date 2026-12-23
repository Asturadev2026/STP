using System.ComponentModel.DataAnnotations;

namespace GenericBank.Api.DTOs.BulkPayment;

public record RejectApprovalRequest([Required] string Reason, string? DecisionCode = null);
public record ApproveApprovalRequest(string? DecisionCode, string? Explanation);
public record EscalateApprovalRequest([Required] string Note);
