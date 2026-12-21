namespace GenericBank.Api.DTOs.Inward;

public class SubmitInwardRequest
{
    public string Reference { get; set; } = string.Empty;
    public DateOnly ValueDate { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string? SenderCountry { get; set; }
    public string? SenderBankBic { get; set; }
    public string BeneficiaryAccount { get; set; } = string.Empty;
    public string BeneficiaryName { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public string Charges { get; set; } = "OUR";
}

public class BuildCoverRequest
{
    public string MessageType { get; set; } = "MT910";   // MT910 | MT942
    public List<Guid> PaymentIds { get; set; } = new();
}

public class SendCoverRequest
{
    public string MessageType { get; set; } = "MT910";
    public string MessageText { get; set; } = string.Empty;
}

public class InwardRejectRequest
{
    public string Reason { get; set; } = string.Empty;
}

public record CheckResult(string Check, bool Passed, string Detail);

public record CoverSendResult(string Reference, string Outcome, string Message, string? PaymentStatus);
