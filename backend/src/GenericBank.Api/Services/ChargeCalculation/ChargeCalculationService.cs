using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Services.ChargeCalculation;

public class ChargeCalculationService : IChargeCalculationService
{
    private readonly IChargeRepository _chargeRepository;

    public ChargeCalculationService(IChargeRepository chargeRepository)
    {
        _chargeRepository = chargeRepository;
    }

    public async Task<ChargeBreakdown> CalculateAsync(string currency, string customerSegment, string chargeOption, decimal amount)
    {
        var rule = await _chargeRepository.GetActiveRuleAsync(currency, customerSegment, chargeOption);
        if (rule is null)
        {
            return new ChargeBreakdown(0, 0, 0, 0);
        }

        var commission = rule.CommissionFixedAmount + Math.Round(amount * rule.CommissionPct, 2);
        commission = Math.Max(commission, rule.CommissionMinAmount);
        if (rule.CommissionMaxAmount is { } max)
        {
            commission = Math.Min(commission, max);
        }

        var overseasFee = rule.IsPercentage
            ? Math.Max(rule.OverseasFeeFixed + Math.Round(amount * rule.OverseasFeePct, 2), rule.OverseasFeeMin)
            : rule.OverseasFeeFixed;

        var total = commission + rule.SwiftFeeAmount + overseasFee;
        return new ChargeBreakdown(commission, rule.SwiftFeeAmount, overseasFee, total);
    }
}
