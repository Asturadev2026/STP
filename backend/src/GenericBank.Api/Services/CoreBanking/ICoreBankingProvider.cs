namespace GenericBank.Api.Services.CoreBanking;

public record CustomerAccount(
    string AccountId,
    string? Iban,
    string Name,
    string Currency,
    string BranchId,
    string BranchName,
    bool IsActive,
    bool IsFrozen,
    decimal AvailableBalance);

public record RemittanceRequest(
    string RemitterAccountId,
    string BeneficiaryName,
    string? BeneficiaryAccountId,
    string? Iban,
    string? Bic,
    string Currency,
    decimal Amount,
    string? PurposeCode,
    string? CountryCode);

public record InwardPostingResult(bool Success, string? PostingRef, string Message);

public record RemittanceResult(bool Success, string? RemittanceId, string Message);

/// <summary>
/// Abstracts the bank's core-banking/payment-rail system (e.g. Finacle + an ESB middleware
/// in the reference MauBank system this app was generalized from). The mock implementation
/// lets the whole app run standalone; a real per-bank adapter implements this same contract.
/// </summary>
public interface ICoreBankingProvider
{
    Task<IReadOnlyList<CustomerAccount>> GetCustomerAccountsAsync(string customerId);
    Task<RemittanceResult> SubmitRemittanceAsync(RemittanceRequest request);
    Task<string?> GetSettlementReferenceAsync(string remittanceId);
    Task<string> GetCustomerSegmentAsync(string customerId);

    /// <summary>
    /// Reserves (debits) funds against an account at submission time, before approval/processing.
    /// Returns false without mutating the balance if the account can't be found or has insufficient
    /// available balance. Pairs with <see cref="ReleaseFundsAsync"/> to return held funds if the
    /// payment is rejected, expires, or fails during processing.
    /// </summary>
    Task<bool> HoldFundsAsync(string accountId, decimal amount);

    /// <summary>Returns previously-held funds to an account (rejection, expiry, or a failed row).</summary>
    Task ReleaseFundsAsync(string accountId, decimal amount);

    /// <summary>
    /// Posts an inward credit: debits the bank's nostro (correspondent) account and credits the
    /// customer account, returning a posting reference. Must be idempotent on
    /// <paramref name="paymentRef"/> — a second call for the same payment returns the original
    /// posting and never moves money twice.
    /// </summary>
    Task<InwardPostingResult> PostInwardCreditAsync(string paymentRef, string accountId, string currency, decimal amount);
}
