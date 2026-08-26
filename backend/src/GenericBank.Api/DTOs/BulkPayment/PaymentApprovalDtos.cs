using System.ComponentModel.DataAnnotations;

namespace GenericBank.Api.DTOs.BulkPayment;

public record RejectApprovalRequest([Required] string Reason);
