using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class ChargeRepository : IChargeRepository
{
    private readonly IDbConnectionFactory _factory;

    public ChargeRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<ChargeRule?> GetActiveRuleAsync(string currency, string customerSegment, string chargeOption)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<ChargeRule>(
            @"SELECT id AS ""Id"", currency AS ""Currency"", customer_segment AS ""CustomerSegment"",
                     charge_option AS ""ChargeOption"", commission_fixed_amount AS ""CommissionFixedAmount"",
                     commission_pct AS ""CommissionPct"", commission_min_amount AS ""CommissionMinAmount"",
                     commission_max_amount AS ""CommissionMaxAmount"", swift_fee_amount AS ""SwiftFeeAmount"",
                     overseas_fee_fixed AS ""OverseasFeeFixed"", overseas_fee_pct AS ""OverseasFeePct"",
                     overseas_fee_min AS ""OverseasFeeMin"", is_percentage AS ""IsPercentage"", is_active AS ""IsActive""
              FROM charge_rules
              WHERE currency = @Currency AND customer_segment = @CustomerSegment AND charge_option = @ChargeOption
                AND is_active = true AND effective_from <= current_date
                AND (effective_to IS NULL OR effective_to >= current_date)
              ORDER BY effective_from DESC LIMIT 1",
            new { Currency = currency, CustomerSegment = customerSegment, ChargeOption = chargeOption });
    }

    public async Task<IReadOnlyList<ChargeRule>> GetAllRulesAsync(ChargeRuleFilter? filter = null)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<ChargeRule>(
            @"SELECT id AS ""Id"", currency AS ""Currency"", customer_segment AS ""CustomerSegment"",
                     charge_option AS ""ChargeOption"", commission_fixed_amount AS ""CommissionFixedAmount"",
                     commission_pct AS ""CommissionPct"", commission_min_amount AS ""CommissionMinAmount"",
                     commission_max_amount AS ""CommissionMaxAmount"", swift_fee_amount AS ""SwiftFeeAmount"",
                     overseas_fee_fixed AS ""OverseasFeeFixed"", overseas_fee_pct AS ""OverseasFeePct"",
                     overseas_fee_min AS ""OverseasFeeMin"", is_percentage AS ""IsPercentage"", is_active AS ""IsActive""
              FROM charge_rules
              WHERE (@Currency::text IS NULL OR currency = @Currency)
                AND (@CustomerSegment::text IS NULL OR customer_segment = @CustomerSegment)
                AND (@ChargeOption::text IS NULL OR charge_option = @ChargeOption)
                AND (@Status::text IS NULL
                     OR (@Status = 'Active' AND is_active = true)
                     OR (@Status = 'Inactive' AND is_active = false))
              ORDER BY currency, customer_segment, effective_from DESC",
            new
            {
                filter?.Currency, filter?.CustomerSegment, filter?.ChargeOption, filter?.Status
            });
        return results.ToList();
    }

    public async Task<Guid> CreateRuleAsync(ChargeRule rule, Guid createdBy)
    {
        using var conn = _factory.CreateConnection();
        var id = await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO charge_rules
                (currency, customer_segment, charge_option, commission_fixed_amount, commission_pct,
                 commission_min_amount, commission_max_amount, swift_fee_amount, overseas_fee_fixed,
                 overseas_fee_pct, overseas_fee_min, is_percentage, created_by)
              VALUES
                (@Currency, @CustomerSegment, @ChargeOption, @CommissionFixedAmount, @CommissionPct,
                 @CommissionMinAmount, @CommissionMaxAmount, @SwiftFeeAmount, @OverseasFeeFixed,
                 @OverseasFeePct, @OverseasFeeMin, @IsPercentage, @CreatedBy)
              RETURNING id",
            new
            {
                rule.Currency, rule.CustomerSegment, rule.ChargeOption, rule.CommissionFixedAmount,
                rule.CommissionPct, rule.CommissionMinAmount, rule.CommissionMaxAmount, rule.SwiftFeeAmount,
                rule.OverseasFeeFixed, rule.OverseasFeePct, rule.OverseasFeeMin, rule.IsPercentage, CreatedBy = createdBy
            });

        await conn.ExecuteAsync(
            @"INSERT INTO charge_history (charge_rule_id, calculated_amount, breakdown, created_at)
              VALUES (@RuleId, 0, @Breakdown::jsonb, now())",
            new
            {
                RuleId = id,
                Breakdown = System.Text.Json.JsonSerializer.Serialize(new
                {
                    action = "CREATED", changedBy = createdBy, rule.Currency, rule.CustomerSegment, rule.ChargeOption
                })
            });

        return id;
    }

    public async Task DeactivateRuleAsync(Guid ruleId, Guid changedBy)
    {
        using var conn = _factory.CreateConnection();
        var rule = await conn.QuerySingleOrDefaultAsync(
            "SELECT currency, customer_segment, charge_option FROM charge_rules WHERE id = @RuleId", new { RuleId = ruleId });

        await conn.ExecuteAsync(
            "UPDATE charge_rules SET is_active = false, effective_to = current_date WHERE id = @RuleId",
            new { RuleId = ruleId });

        await conn.ExecuteAsync(
            @"INSERT INTO charge_history (charge_rule_id, calculated_amount, breakdown, created_at)
              VALUES (@RuleId, 0, @Breakdown::jsonb, now())",
            new
            {
                RuleId = ruleId,
                Breakdown = System.Text.Json.JsonSerializer.Serialize(new
                {
                    action = "DEACTIVATED", changedBy, currency = rule?.currency, customerSegment = rule?.customer_segment, chargeOption = rule?.charge_option
                })
            });
    }

    public async Task<IReadOnlyList<ChargeHistoryItem>> GetHistoryAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<ChargeHistoryItem>(
            @"SELECT ch.id AS ""Id"", ch.charge_rule_id AS ""ChargeRuleId"", cr.currency AS ""Currency"",
                     cr.customer_segment AS ""CustomerSegment"", u.username AS ""ChangedByUsername"",
                     ch.breakdown::text AS ""Breakdown"", ch.created_at AS ""CreatedAt""
              FROM charge_history ch
              LEFT JOIN charge_rules cr ON cr.id = ch.charge_rule_id
              LEFT JOIN users u ON u.id = (ch.breakdown->>'changedBy')::uuid
              ORDER BY ch.created_at DESC");
        return results.ToList();
    }
}
