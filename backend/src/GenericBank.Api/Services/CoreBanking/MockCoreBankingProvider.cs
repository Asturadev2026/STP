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

    public async Task<InwardPostingResult> PostInwardCreditAsync(string paymentRef, string accountId, string currency, decimal amount)
    {
        using var conn = _dbFactory.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        // The unique constraint on payment_ref is the "never credit twice" guard: only the call
        // that wins this insert moves money; any repeat gets the original posting back.
        var postingRef = $"MOCK-POST-{Guid.NewGuid():N}"[..21].ToUpperInvariant();
        var inserted = await conn.ExecuteAsync(
            @"INSERT INTO mock_inward_postings (posting_ref, payment_ref, account_id, currency, amount)
              VALUES (@PostingRef, @PaymentRef, @AccountId, @Currency, @Amount)
              ON CONFLICT (payment_ref) DO NOTHING",
            new { PostingRef = postingRef, PaymentRef = paymentRef, AccountId = accountId, Currency = currency, Amount = amount }, tx);

        if (inserted == 0)
        {
            var existing = await conn.QuerySingleAsync<string>(
                "SELECT posting_ref FROM mock_inward_postings WHERE payment_ref = @PaymentRef", new { PaymentRef = paymentRef }, tx);
            tx.Commit();
            return new InwardPostingResult(true, existing, "Already posted; no further movement.");
        }

        var credited = await conn.ExecuteAsync(
            @"UPDATE mock_core_banking_accounts SET available_balance = available_balance + @Amount
              WHERE account_id = @AccountId AND currency = @Currency AND is_active AND NOT is_frozen",
            new { AccountId = accountId, Currency = currency, Amount = amount }, tx);
        if (credited == 0)
        {
            tx.Rollback();
            return new InwardPostingResult(false, null, "Customer account not found, inactive or in a different currency.");
        }

        // Nostro rows are created on demand with a large opening balance (mock only).
        await conn.ExecuteAsync(
            @"INSERT INTO mock_nostro_accounts (currency, balance) VALUES (@Currency, 10000000)
              ON CONFLICT (currency) DO NOTHING", new { Currency = currency }, tx);
        await conn.ExecuteAsync(
            "UPDATE mock_nostro_accounts SET balance = balance - @Amount WHERE currency = @Currency",
            new { Currency = currency, Amount = amount }, tx);

        tx.Commit();
        _logger.LogInformation("[MockCoreBankingProvider] Inward credit {Amount} {Currency} to {AccountId}, posting {PostingRef}",
            amount, currency, accountId, postingRef);
        return new InwardPostingResult(true, postingRef, "Posted.");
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
