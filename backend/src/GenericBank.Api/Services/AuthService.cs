using System.Text.Json;
using GenericBank.Api.Configuration;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Helpers;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services;

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private const int OtpExpiryMinutes = 10;
    private const int OtpMaxAttempts = 3;

    private readonly IAuthRepository _repo;
    private readonly ISystemConfigRepository _configRepo;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AuthService> _logger;
    private readonly BankConfig _bankConfig;
    private readonly JwtConfig _jwtConfig;

    public AuthService(
        IAuthRepository repo,
        ISystemConfigRepository configRepo,
        IEmailSender emailSender,
        ILogger<AuthService> logger,
        IOptions<BankConfig> bankConfig,
        IOptions<JwtConfig> jwtConfig)
    {
        _repo = repo;
        _configRepo = configRepo;
        _emailSender = emailSender;
        _logger = logger;
        _bankConfig = bankConfig.Value;
        _jwtConfig = jwtConfig.Value;
    }

    // IEmailSender is a singleton with no scoped/disposable dependencies of its own, so firing
    // its send off in the background (rather than awaiting it) is safe without needing a fresh
    // DI scope. This exists because a real SMTP send routinely added multiple seconds to every
    // login/OTP-issuing request when awaited inline — the caller only needs the OTP recorded in
    // the DB before responding, not proof the email has already left the building.
    private void SendEmailInBackground(string to, string subject, string body)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _emailSender.SendAsync(to, subject, body);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background email send to {To} failed (subject: {Subject})", to, subject);
            }
        });
    }

    public async Task<(bool Success, string Message, Guid? UserId)> LoginAsync(string username, string password, string? ip)
    {
        var user = await _repo.GetByUsernameAsync(username);
        if (user is null)
        {
            await _repo.InsertAuditLogAsync(null, AuditActions.Login, "FAILED", JsonSerializer.Serialize("Unknown username."), ip);
            return (false, "Invalid username or password.", null);
        }

        // Maintenance mode blocks everyone except SUPER_ADMIN, who needs to be able to log
        // in to turn it back off. Checked right after we know the role, before any other
        // outcome, so it takes priority over locked/inactive/bad-password messaging.
        if (user.Role != UserRoles.SuperAdmin && await IsMaintenanceModeOnAsync())
        {
            await _repo.InsertAuditLogAsync(user.Id, AuditActions.Login, "FAILED", JsonSerializer.Serialize("Blocked: maintenance mode is on."), ip);
            return (false, $"{_bankConfig.DisplayName} is currently undergoing scheduled maintenance. Please try again shortly.", null);
        }

        if (user.IsLocked)
        {
            await _repo.InsertAuditLogAsync(user.Id, AuditActions.Login, "FAILED", JsonSerializer.Serialize("Account is locked."), ip);
            return (false, "This account is locked. Contact your administrator.", null);
        }

        if (!user.IsActive)
        {
            return (false, "This account is inactive.", null);
        }

        if (!PasswordHelper.Verify(password, user.PasswordHash))
        {
            await _repo.IncrementFailedAttemptsAsync(user.Id);
            if (user.FailedAttempts + 1 >= MaxFailedAttempts)
            {
                await _repo.LockUserAsync(user.Id);
                await _repo.InsertAuditLogAsync(user.Id, AuditActions.Login, "FAILED", JsonSerializer.Serialize("Too many failed attempts — account locked."), ip);
                SendEmailInBackground(user.Email, $"{_bankConfig.DisplayName} account locked", Email.EmailTemplates.AccountLocked(_bankConfig.DisplayName));
                return (false, "Too many failed attempts. Account locked.", null);
            }
            await _repo.InsertAuditLogAsync(user.Id, AuditActions.Login, "FAILED", JsonSerializer.Serialize("Incorrect password."), ip);
            return (false, "Invalid username or password.", null);
        }

        await _repo.ResetFailedAttemptsAsync(user.Id);
        await IssueOtpAsync(user, OtpPurposes.Login);
        await _repo.InsertAuditLogAsync(user.Id, AuditActions.Login, "PENDING", JsonSerializer.Serialize("OTP sent — awaiting verification."), ip);

        return (true, "OTP sent. Please verify to continue.", user.Id);
    }

    public async Task<(bool Success, string Message, string? Token, User? User)> VerifyOtpAsync(Guid userId, string code)
    {
        var user = await _repo.GetByIdAsync(userId);
        if (user is null)
        {
            return (false, "User not found.", null, null);
        }

        var otp = await _repo.GetLatestOtpAsync(userId, OtpPurposes.Login);
        var verifyResult = await VerifyOtpInternalAsync(otp, code);
        if (!verifyResult.Success)
        {
            await _repo.InsertAuditLogAsync(user.Id, AuditActions.OtpVerify, "FAILED", JsonSerializer.Serialize(verifyResult.Message), null);
            await _repo.InsertTransactionSecurityLogAsync(user.Id, BuildLoginScorecard(otpValidated: false));
            return (false, verifyResult.Message, null, null);
        }

        await _repo.RecordLoginAsync(user.Id, null);
        await _repo.InsertAuditLogAsync(user.Id, AuditActions.OtpVerify, "SUCCESS", JsonSerializer.Serialize("OTP verified successfully."), null);
        await _repo.InsertTransactionSecurityLogAsync(user.Id, BuildLoginScorecard(otpValidated: true));
        var token = JwtHelper.GenerateToken(user, _jwtConfig);
        return (true, "Login successful.", token, user);
    }

    /// <summary>
    /// Per-login "security scorecard": password/captcha are always VALIDATED here (a failed
    /// login never reaches OTP verification), security question and device checks are N/A
    /// (neither feature is implemented in this generic build — see CLAUDE.md), and geo is
    /// whatever the (currently no-op) IP geolocation provider would report.
    /// </summary>
    private static string BuildLoginScorecard(bool otpValidated) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            status = otpValidated ? "SUCCESS" : "FAILED",
            password = "VALIDATED",
            captcha = "VALIDATED",
            otp = otpValidated ? "VALIDATED" : "FAILED",
            security_question = "N/A",
            device = "N/A",
            geo = "N/A"
        });

    public async Task<(bool Success, string Message)> ResendOtpAsync(Guid userId)
    {
        var user = await _repo.GetByIdAsync(userId);
        if (user is null)
        {
            return (false, "User not found.");
        }
        await IssueOtpAsync(user, OtpPurposes.Login);
        await _repo.InsertAuditLogAsync(user.Id, AuditActions.OtpResend, "SUCCESS", null, null);
        return (true, "A new OTP has been sent.");
    }

    public async Task<(bool Success, string Message, string? TemporaryPassword)> RegisterAsync(RegisterRequest request, Guid createdBy, string creatorRole)
    {
        if (!UserRoles.CanCreate(creatorRole, request.Role))
        {
            return (false, $"A {creatorRole} cannot create a {request.Role} user.", null);
        }

        var existingUsername = await _repo.GetByUsernameAsync(request.Username);
        if (existingUsername is not null)
        {
            return (false, "Username already exists.", null);
        }

        var existingEmail = await _repo.GetByEmailAsync(request.Email);
        if (existingEmail is not null)
        {
            return (false, "A user with this email already exists.", null);
        }

        var tempPassword = PasswordHelper.GenerateTemporaryPassword();
        var user = new User
        {
            Username = request.Username,
            FullName = request.FullName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            PasswordHash = PasswordHelper.Hash(tempPassword),
            Role = request.Role,
            CustomerSegment = request.CustomerSegment,
            CoreBankingCustomerId = request.CoreBankingCustomerId,
            TempPassword = true,
            FirstLogin = true,
            IsActive = true,
            CreatedBy = createdBy
        };

        var newUserId = await _repo.CreateUserAsync(user);

        SendEmailInBackground(
            request.Email,
            $"Your {_bankConfig.DisplayName} account",
            Email.EmailTemplates.TemporaryPassword(_bankConfig.DisplayName, request.Username, tempPassword));

        await _repo.InsertAuditLogAsync(createdBy, AuditActions.UserRegistration, "SUCCESS",
            System.Text.Json.JsonSerializer.Serialize(new { newUserId, request.Username, request.Role }), null);

        return (true, "User registered successfully.", tempPassword);
    }

    public async Task<(bool Success, string Message, string? TemporaryPassword)> RegisterCustomerAsync(RegisterCustomerRequest request, Guid createdBy)
    {
        var existing = await _repo.GetByEmailAsync(request.Email);
        if (existing is not null)
        {
            return (false, "A customer with this email already exists.", null);
        }

        // Customers don't choose their own username at registration (the original flow this
        // is generalized from doesn't collect one either) — derive one from their name plus
        // a short random suffix to keep it unique and readable.
        var baseUsername = new string(request.FullName.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c)).ToArray());
        if (string.IsNullOrEmpty(baseUsername))
        {
            baseUsername = "customer";
        }
        var username = $"{baseUsername}{System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 9999)}";

        var tempPassword = PasswordHelper.GenerateTemporaryPassword();
        var user = new User
        {
            Username = username,
            FullName = request.FullName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            PasswordHash = PasswordHelper.Hash(tempPassword),
            Role = UserRoles.Customer,
            CustomerSegment = "RETAIL",
            CoreBankingCustomerId = request.RegistrationNumber,
            TempPassword = true,
            FirstLogin = true,
            IsActive = true,
            CreatedBy = createdBy
        };

        var newUserId = await _repo.CreateUserAsync(user);

        SendEmailInBackground(
            request.Email,
            $"Your {_bankConfig.DisplayName} account",
            Email.EmailTemplates.TemporaryPassword(_bankConfig.DisplayName, username, tempPassword));

        await _repo.InsertAuditLogAsync(createdBy, AuditActions.UserRegistration, "SUCCESS",
            System.Text.Json.JsonSerializer.Serialize(new { newUserId, username, role = UserRoles.Customer }), null);

        return (true, $"Customer registered as '{username}'. Credentials have been emailed.", tempPassword);
    }

    public async Task<(bool Success, string Message)> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword)
    {
        var user = await _repo.GetByIdAsync(userId);
        if (user is null)
        {
            return (false, "User not found.");
        }

        if (!PasswordHelper.Verify(currentPassword, user.PasswordHash))
        {
            return (false, "Current password is incorrect.");
        }

        await _repo.SetPasswordAsync(userId, PasswordHelper.Hash(newPassword), tempPassword: false);
        if (user.FirstLogin)
        {
            await _repo.MarkFirstLoginCompleteAsync(userId);
        }

        await _repo.InsertAuditLogAsync(userId, AuditActions.ChangePassword, "SUCCESS", null, null);

        return (true, "Password changed successfully.");
    }

    public async Task<(bool Success, string Message)> ForgotPasswordAsync(string email)
    {
        const string genericMessage = "If that email is registered, a temporary password has been sent to it.";

        var user = await _repo.GetByEmailAsync(email);
        if (user is null)
        {
            // Do not reveal whether the email is registered — same response either way.
            return (true, genericMessage);
        }

        var tempPassword = PasswordHelper.GenerateTemporaryPassword();
        await _repo.SetPasswordAsync(user.Id, PasswordHelper.Hash(tempPassword), tempPassword: true);

        SendEmailInBackground(
            user.Email,
            $"Your {_bankConfig.DisplayName} password reset",
            Email.EmailTemplates.ForgotPasswordReset(_bankConfig.DisplayName, user.Username, tempPassword));

        await _repo.InsertAuditLogAsync(user.Id, AuditActions.ForgotPasswordReset, "SUCCESS", null, null);
        return (true, genericMessage);
    }

    public async Task<(bool Success, string Message)> UnlockAccountAsync(Guid userId, Guid actorId, string actorRole)
    {
        await _repo.UnlockUserAsync(userId);
        var action = actorRole == UserRoles.SuperAdmin ? AuditActions.SuperAdminUnlockAdmin : AuditActions.AdminUnlockUser;
        await _repo.InsertAuditLogAsync(actorId, action, "SUCCESS", JsonSerializer.Serialize($"Unlocked user {userId}."), null);
        return (true, "Account unlocked.");
    }

    public async Task<(bool Success, string Message)> LockAccountAsync(Guid userId, Guid actorId, string actorRole)
    {
        await _repo.LockUserAsync(userId);
        var action = actorRole == UserRoles.SuperAdmin ? AuditActions.SuperAdminLockAdmin : AuditActions.AdminLockUser;
        await _repo.InsertAuditLogAsync(actorId, action, "SUCCESS", JsonSerializer.Serialize($"Locked user {userId}."), null);
        return (true, "Account locked.");
    }

    public async Task<(bool Success, string Message, string? TemporaryPassword)> ResetPasswordByAdminAsync(Guid userId, Guid actorId, string actorRole)
    {
        var user = await _repo.GetByIdAsync(userId);
        if (user is null)
        {
            return (false, "User not found.", null);
        }

        var tempPassword = PasswordHelper.GenerateTemporaryPassword();
        await _repo.SetPasswordAsync(userId, PasswordHelper.Hash(tempPassword), tempPassword: true);

        SendEmailInBackground(
            user.Email,
            $"Your {_bankConfig.DisplayName} password has been reset",
            Email.EmailTemplates.PasswordResetByAdmin(_bankConfig.DisplayName, user.Username, tempPassword));

        var action = actorRole == UserRoles.Rm ? AuditActions.RmResetCustomerPassword : AuditActions.ResetPassword;
        await _repo.InsertAuditLogAsync(actorId, action, "SUCCESS", JsonSerializer.Serialize($"Reset password for {user.Username}."), null);

        return (true, "Password reset.", tempPassword);
    }

    public Task<User?> GetUserAsync(Guid userId) => _repo.GetByIdAsync(userId);

    private async Task<bool> IsMaintenanceModeOnAsync()
    {
        var raw = await _configRepo.GetValueAsync("maintenance_mode");
        return raw is not null && JsonSerializer.Deserialize<bool>(raw);
    }

    private async Task IssueOtpAsync(User user, string purpose)
    {
        var code = OtpHelper.GenerateCode();
        await _repo.CreateOtpAsync(new OtpCode
        {
            UserId = user.Id,
            CodeHash = PasswordHelper.Hash(code),
            Purpose = purpose,
            MaxAttempts = OtpMaxAttempts,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(OtpExpiryMinutes)
        });

        SendEmailInBackground(
            user.Email,
            $"{_bankConfig.DisplayName} verification code",
            Email.EmailTemplates.Otp(_bankConfig.DisplayName, code, OtpExpiryMinutes));
    }

    private async Task<(bool Success, string Message)> VerifyOtpInternalAsync(OtpCode? otp, string code)
    {
        if (otp is null || otp.ConsumedAt is not null)
        {
            return (false, "No active OTP found. Please request a new one.");
        }

        if (otp.ExpiresAt < DateTimeOffset.UtcNow)
        {
            return (false, "OTP has expired. Please request a new one.");
        }

        if (otp.Attempts >= otp.MaxAttempts)
        {
            return (false, "Maximum OTP attempts exceeded. Please request a new one.");
        }

        if (!PasswordHelper.Verify(code, otp.CodeHash))
        {
            await _repo.IncrementOtpAttemptsAsync(otp.Id);
            return (false, "Incorrect code.");
        }

        await _repo.ConsumeOtpAsync(otp.Id);
        return (true, "OK");
    }
}
