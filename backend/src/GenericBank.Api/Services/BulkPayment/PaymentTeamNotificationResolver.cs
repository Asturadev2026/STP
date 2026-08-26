using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Services.BulkPayment;

public interface IPaymentTeamNotificationResolver
{
    /// <summary>The generic payment-team notification list plus the submitting customer's own
    /// RM (whoever registered them), deduped.</summary>
    Task<IReadOnlyList<string>> ResolveAsync(Guid submittingUserId);
}

public class PaymentTeamNotificationResolver : IPaymentTeamNotificationResolver
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuthRepository _authRepository;

    public PaymentTeamNotificationResolver(IDbConnectionFactory dbFactory, IAuthRepository authRepository)
    {
        _dbFactory = dbFactory;
        _authRepository = authRepository;
    }

    public async Task<IReadOnlyList<string>> ResolveAsync(Guid submittingUserId)
    {
        var recipients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using (var conn = _dbFactory.CreateConnection())
        {
            var recipientsJson = await conn.ExecuteScalarAsync<string?>(
                "SELECT value::text FROM system_config WHERE key = 'payment_team_notification_emails'");
            if (!string.IsNullOrWhiteSpace(recipientsJson))
            {
                foreach (var email in System.Text.Json.JsonSerializer.Deserialize<List<string>>(recipientsJson) ?? new List<string>())
                {
                    recipients.Add(email);
                }
            }
        }

        var customer = await _authRepository.GetByIdAsync(submittingUserId);
        if (customer?.CreatedBy is { } rmId)
        {
            var rm = await _authRepository.GetByIdAsync(rmId);
            if (rm is { Role: UserRoles.Rm })
            {
                recipients.Add(rm.Email);
            }
        }

        return recipients.ToList();
    }
}
