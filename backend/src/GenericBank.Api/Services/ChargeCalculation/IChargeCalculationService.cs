namespace GenericBank.Api.Services.ChargeCalculation;

public record ChargeBreakdown(decimal Commission, decimal SwiftFee, decimal OverseasFee, decimal Total);

public interface IChargeCalculationService
{
    Task<ChargeBreakdown> CalculateAsync(string currency, string customerSegment, string chargeOption, decimal amount);
}
