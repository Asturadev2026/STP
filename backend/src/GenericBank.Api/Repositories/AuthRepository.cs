using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class AuthRepository : IAuthRepository
{
    private readonly IDbConnectionFactory _factory;

    public AuthRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            "SELECT id AS \"Id\", username AS \"Username\", full_name AS \"FullName\", email AS \"Email\", phone_number AS \"PhoneNumber\", " +
            "password_hash AS \"PasswordHash\", role AS \"Role\", customer_segment AS \"CustomerSegment\", " +
            "core_banking_customer_id AS \"CoreBankingCustomerId\", is_locked AS \"IsLocked\", failed_attempts AS \"FailedAttempts\", " +
            "locked_at AS \"LockedAt\", is_active AS \"IsActive\", temp_password AS \"TempPassword\", first_login AS \"FirstLogin\", " +
            "password_changed_at AS \"PasswordChangedAt\", password_expires_at AS \"PasswordExpiresAt\", last_login_at AS \"LastLoginAt\", " +
            "created_by AS \"CreatedBy\", created_at AS \"CreatedAt\" " +
            "FROM users WHERE lower(username) = lower(@Username)",
            new { Username = username });
    }

    public async Task<User?> GetByIdAsync(Guid id)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            "SELECT id AS \"Id\", username AS \"Username\", full_name AS \"FullName\", email AS \"Email\", phone_number AS \"PhoneNumber\", " +
            "password_hash AS \"PasswordHash\", role AS \"Role\", customer_segment AS \"CustomerSegment\", " +
            "core_banking_customer_id AS \"CoreBankingCustomerId\", is_locked AS \"IsLocked\", failed_attempts AS \"FailedAttempts\", " +
            "locked_at AS \"LockedAt\", is_active AS \"IsActive\", temp_password AS \"TempPassword\", first_login AS \"FirstLogin\", " +
            "password_changed_at AS \"PasswordChangedAt\", password_expires_at AS \"PasswordExpiresAt\", last_login_at AS \"LastLoginAt\", " +
            "created_by AS \"CreatedBy\", created_at AS \"CreatedAt\" " +
            "FROM users WHERE id = @Id",
            new { Id = id });
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            "SELECT id AS \"Id\", username AS \"Username\", email AS \"Email\", role AS \"Role\", " +
            "password_hash AS \"PasswordHash\", is_active AS \"IsActive\", is_locked AS \"IsLocked\" " +
            "FROM users WHERE lower(email) = lower(@Email)",
            new { Email = email });
    }

    public async Task<Guid> CreateUserAsync(User user)
    {
        using var conn = _factory.CreateConnection();
        var id = await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO users
                (username, full_name, email, phone_number, password_hash, role, customer_segment,
                 core_banking_customer_id, temp_password, first_login, is_active, created_by, created_at)
              VALUES
                (@Username, @FullName, @Email, @PhoneNumber, @PasswordHash, @Role, @CustomerSegment,
                 @CoreBankingCustomerId, @TempPassword, @FirstLogin, @IsActive, @CreatedBy, now())
              RETURNING id",
            user);
        return id;
    }

    public async Task IncrementFailedAttemptsAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET failed_attempts = failed_attempts + 1 WHERE id = @UserId",
            new { UserId = userId });
    }

    public async Task ResetFailedAttemptsAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET failed_attempts = 0 WHERE id = @UserId",
            new { UserId = userId });
    }

    public async Task LockUserAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET is_locked = true, locked_at = now() WHERE id = @UserId",
            new { UserId = userId });
    }

    public async Task UnlockUserAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET is_locked = false, failed_attempts = 0, locked_at = NULL WHERE id = @UserId",
            new { UserId = userId });
    }

    public async Task SetPasswordAsync(Guid userId, string passwordHash, bool tempPassword)
    {
        using var conn = _factory.CreateConnection();
        // Setting a temporary password always re-arms first_login, so a forced
        // change-password gate applies again even if the user had already completed
        // their original first login (e.g. an admin-triggered reset).
        await conn.ExecuteAsync(
            @"UPDATE users SET password_hash = @PasswordHash, temp_password = @TempPassword,
                first_login = CASE WHEN @TempPassword THEN true ELSE first_login END,
                password_changed_at = now() WHERE id = @UserId",
            new { UserId = userId, PasswordHash = passwordHash, TempPassword = tempPassword });
        await conn.ExecuteAsync(
            "INSERT INTO password_history (user_id, password_hash) VALUES (@UserId, @PasswordHash)",
            new { UserId = userId, PasswordHash = passwordHash });
    }

    public async Task MarkFirstLoginCompleteAsync(Guid userId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET first_login = false WHERE id = @UserId",
            new { UserId = userId });
    }

    public async Task RecordLoginAsync(Guid userId, string? ip)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE users SET last_login_at = now(), last_login_ip = @Ip::inet WHERE id = @UserId",
            new { UserId = userId, Ip = ip });
    }

    public async Task<Guid> CreateOtpAsync(OtpCode otp)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO otp_codes (user_id, code_hash, purpose, max_attempts, expires_at)
              VALUES (@UserId, @CodeHash, @Purpose, @MaxAttempts, @ExpiresAt)
              RETURNING id",
            otp);
    }

    public async Task<OtpCode?> GetLatestOtpAsync(Guid userId, string purpose)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<OtpCode>(
            @"SELECT id AS ""Id"", user_id AS ""UserId"", code_hash AS ""CodeHash"", purpose AS ""Purpose"",
                     attempts AS ""Attempts"", max_attempts AS ""MaxAttempts"", consumed_at AS ""ConsumedAt"",
                     expires_at AS ""ExpiresAt"", created_at AS ""CreatedAt""
              FROM otp_codes
              WHERE user_id = @UserId AND purpose = @Purpose
              ORDER BY created_at DESC LIMIT 1",
            new { UserId = userId, Purpose = purpose });
    }

    public async Task IncrementOtpAttemptsAsync(Guid otpId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE otp_codes SET attempts = attempts + 1 WHERE id = @OtpId",
            new { OtpId = otpId });
    }

    public async Task ConsumeOtpAsync(Guid otpId)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE otp_codes SET consumed_at = now() WHERE id = @OtpId",
            new { OtpId = otpId });
    }

    public async Task InsertAuditLogAsync(Guid? userId, string action, string status, string? detailsJson, string? ip)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO audit_log (user_id, action, action_status, details, ip_address)
              VALUES (@UserId, @Action, @Status, @Details::jsonb, @Ip::inet)",
            new { UserId = userId, Action = action, Status = status, Details = detailsJson, Ip = ip });
    }

    public async Task InsertTransactionSecurityLogAsync(Guid? userId, string scorecardJson)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"INSERT INTO transaction_security_log (user_id, event_type, scorecard)
              VALUES (@UserId, 'LOGIN', @Scorecard::jsonb)",
            new { UserId = userId, Scorecard = scorecardJson });
    }
}
