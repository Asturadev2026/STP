namespace GenericBank.Api.Services.Aml;

public record AmlRiskResult(bool IsHighRisk, string Reason);

public interface IAmlProvider
{
    Task<AmlRiskResult> CheckRiskAsync(string customerId, string beneficiaryName, string? countryCode, string? purposeCode);
}
