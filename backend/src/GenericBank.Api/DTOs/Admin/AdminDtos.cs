using System.ComponentModel.DataAnnotations;

namespace GenericBank.Api.DTOs.Admin;

public record CreateChargeRuleRequest(
    [Required] string Currency,
    [Required] string CustomerSegment,
    [Required] string ChargeOption,
    decimal CommissionFixedAmount,
    decimal CommissionPct,
    decimal CommissionMinAmount,
    decimal? CommissionMaxAmount,
    decimal SwiftFeeAmount,
    decimal OverseasFeeFixed,
    decimal OverseasFeePct,
    decimal OverseasFeeMin,
    bool IsPercentage);

public record UpdateSystemConfigRequest([Required] string Key, [Required] object Value);

public record SetMaintenanceRequest(bool Enabled, string? Message);
