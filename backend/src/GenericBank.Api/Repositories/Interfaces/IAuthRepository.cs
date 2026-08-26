using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Repositories.Interfaces;

public interface IAuthRepository
{
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetByEmailAsync(string email);
    Task<Guid> CreateUserAsync(User user);
    Task IncrementFailedAttemptsAsync(Guid userId);
    Task ResetFailedAttemptsAsync(Guid userId);
    Task LockUserAsync(Guid userId);
    Task UnlockUserAsync(Guid userId);
    Task SetPasswordAsync(Guid userId, string passwordHash, bool tempPassword);
    Task MarkFirstLoginCompleteAsync(Guid userId);
    Task RecordLoginAsync(Guid userId, string? ip);

    Task<Guid> CreateOtpAsync(OtpCode otp);
    Task<OtpCode?> GetLatestOtpAsync(Guid userId, string purpose);
    Task IncrementOtpAttemptsAsync(Guid otpId);
    Task ConsumeOtpAsync(Guid otpId);

    Task InsertAuditLogAsync(Guid? userId, string action, string status, string? detailsJson, string? ip);

    /// <summary>scorecardJson must include a top-level "status" key ("SUCCESS"/"FAILED") — the
    /// listing/export queries filter on scorecard->>'status' rather than a separate column.</summary>
    Task InsertTransactionSecurityLogAsync(Guid? userId, string scorecardJson);
}
