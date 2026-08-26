using Dapper;
using GenericBank.Api.Configuration;

namespace GenericBank.Api.Services.CoreBanking;

/// <summary>
/// Seeds each customer with a couple of fake accounts on first use and always logs+succeeds
/// remittance submissions, so the app runs fully standalone with zero external core-banking
/// connectivity. Balances are persisted in Postgres (`mock_core_banking_accounts`) rather than
/// held in memory, so they survive a backend restart, and are debited via
/// <see cref="HoldFundsAsync"/> at submission time, not at remittance settlement — see
/// <see cref="ReleaseFundsAsync"/> for the refund path on rejection/expiry/failure.
/// </summary>
public class MockCoreBankingProvider : ICoreBankingProvider
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ILogger<MockCoreBankingProvider> _logger;

    public MockCoreBankingProvider(IDbConnectionFactory dbFactory, ILogger<MockCoreBankingProvider> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CustomerAccount>> GetCustomerAccountsAsync(string customerId)
    {
        using var conn = _dbFactory.CreateConnection();
        var existing = (await conn.QueryAsync<AccountRow>(
            @"SELECT account_id AS ""AccountId"", iban AS ""Iban"", name AS ""Name"", currency AS ""Currency"",
                     branch_id AS ""BranchId"", branch_name AS ""BranchName"", is_active AS ""IsActive"",
                     is_frozen AS ""IsFrozen"", available_balance AS ""AvailableBalance""
              FROM mock_core_banking_accounts WHERE customer_id = @CustomerId ORDER BY account_id",
            new { CustomerId = customerId })).ToList();

        if (existing.Count > 0)
        {
            return existing.Select(ToCustomerAccount).ToList();
        }

        var seeded = new[]
        {
            new AccountRow
            {
                AccountId = $"{customerId}-USD-001", Iban = $"GB00MOCK{customerId}USD".ToUpperInvariant(),
                Name = "Primary Current Account", Currency = "USD", BranchId = "001", BranchName = "Main Branch",
                IsActive = true, IsFrozen = false, AvailableBalance = 50_000m
            },
            new AccountRow
            {
                AccountId = $"{customerId}-EUR-001", Iban = $"GB00MOCK{customerId}EUR".ToUpperInvariant(),
                Name = "Secondary Account", Currency = "EUR", BranchId = "001", BranchName = "Main Branch",
                IsActive = true, IsFrozen = false, AvailableBalance = 25_000m
            }
        };

        foreach (var account in seeded)
        {
            await conn.ExecuteAsync(
                @"INSERT INTO mock_core_banking_accounts
                    (account_id, customer_id, iban, name, currency, branch_id, branch_name, is_active, is_frozen, available_balance)
                  VALUES
                    (@AccountId, @CustomerId, @Iban, @Name, @Currency, @BranchId, @BranchName, @IsActive, @IsFrozen, @AvailableBalance)
                  ON CONFLICT (account_id) DO NOTHING",
                new
                {
                    account.AccountId, CustomerId = customerId, account.Iban, account.Name, account.Currency,
                    account.BranchId, account.BranchName, account.IsActive, account.IsFrozen, account.AvailableBalance
                });
        }

        return seeded.Select(ToCustomerAccount).ToList();
    }

    public Task<RemittanceResult> SubmitRemittanceAsync(RemittanceRequest request)
    {
        _logger.LogInformation(
            "[MockCoreBankingProvider] Submitting remittance {Amount} {Currency} from {Remitter} to {Beneficiary}",
            request.Amount, request.Currency, request.RemitterAccountId, request.BeneficiaryName);

        // Balance is already debited via HoldFundsAsync at submission time, so settlement
        // itself doesn't touch the balance again — a failed row releases the hold instead.
        var remittanceId = $"MOCK-RMT-{Guid.NewGuid():N}"[..20];
        return Task.FromResult(new RemittanceResult(true, remittanceId, "Remittance accepted (mock)."));
    }

    public Task<string?> GetSettlementReferenceAsync(string remittanceId)
        => Task.FromResult<string?>($"MOCK-UETR-{remittanceId}");

    public Task<string> GetCustomerSegmentAsync(string customerId) => Task.FromResult("RETAIL");

    public async Task<bool> HoldFundsAsync(string accountId, decimal amount)
    {
        using var conn = _dbFactory.CreateConnection();
        // The WHERE clause makes this an atomic check-and-debit — no separate read-then-write
        // race window between checking the balance and deducting from it.
        var rowsAffected = await conn.ExecuteAsync(
            @"UPDATE mock_core_banking_accounts SET available_balance = available_balance - @Amount
              WHERE account_id = @AccountId AND available_balance >= @Amount",
            new { AccountId = accountId, Amount = amount });

        if (rowsAffected == 0)
        {
            return false;
        }

        _logger.LogInformation("[MockCoreBankingProvider] Held {Amount} on {AccountId}", amount, accountId);
        return true;
    }

    public async Task ReleaseFundsAsync(string accountId, decimal amount)
    {
        using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE mock_core_banking_accounts SET available_balance = available_balance + @Amount WHERE account_id = @AccountId",
            new { AccountId = accountId, Amount = amount });
        _logger.LogInformation("[MockCoreBankingProvider] Released {Amount} on {AccountId}", amount, accountId);
    }

    private static CustomerAccount ToCustomerAccount(AccountRow r) =>
        new(r.AccountId, r.Iban, r.Name, r.Currency, r.BranchId, r.BranchName, r.IsActive, r.IsFrozen, r.AvailableBalance);

    // Dapper maps constructor-positional records unreliably in this codebase (see the identical
    // workaround for PendingApprovalListItem) — query into this plain class instead and
    // construct CustomerAccount records manually via ToCustomerAccount.
    private class AccountRow
    {
        public string AccountId { get; set; } = string.Empty;
        public string? Iban { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Currency { get; set; } = string.Empty;
        public string BranchId { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsFrozen { get; set; }
        public decimal AvailableBalance { get; set; }
    }
}
