namespace GenericBank.Api.Models.Entities;

public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? CustomerSegment { get; set; }
    public string? CoreBankingCustomerId { get; set; }
    public bool IsLocked { get; set; }
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LockedAt { get; set; }
    public bool IsActive { get; set; }
    public bool TempPassword { get; set; }
    public bool FirstLogin { get; set; }
    public DateTimeOffset? PasswordChangedAt { get; set; }
    public DateTimeOffset? PasswordExpiresAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class UserRoles
{
    public const string Admin = "ADMIN";
    public const string Customer = "CUSTOMER";
    public const string Rm = "RM";
    public const string SuperAdmin = "SUPER_ADMIN";
    public const string PaymentTeam = "PAYMENT_TEAM";

    /// <summary>
    /// Strict creation hierarchy: SUPER_ADMIN creates only ADMIN; ADMIN creates only RM or
    /// PAYMENT_TEAM ("Transaction Viewer"); RM creates only CUSTOMER. No role may create a
    /// user of its own or a higher tier.
    /// </summary>
    private static readonly Dictionary<string, string[]> AllowedCreations = new()
    {
        [SuperAdmin] = new[] { Admin },
        [Admin] = new[] { Rm, PaymentTeam },
        [Rm] = new[] { Customer },
    };

    public static bool CanCreate(string creatorRole, string targetRole) =>
        AllowedCreations.TryGetValue(creatorRole, out var allowed) && allowed.Contains(targetRole);
}

public class OtpCode
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class OtpPurposes
{
    public const string Login = "LOGIN";
}

/// <summary>Audit action taxonomy shown in the Security Audit Logs UI's Action filter.</summary>
public static class AuditActions
{
    public const string Login = "LOGIN";
    public const string Logout = "LOGOUT";
    public const string OtpVerify = "OTP_VERIFY";
    public const string OtpAttempt = "OTP_ATTEMPT";
    public const string OtpResend = "OTP_RESEND";
    public const string UserRegistration = "USER_REGISTRATION";
    public const string ChangePassword = "CHANGE_PASSWORD";
    public const string ResetPassword = "RESET_PASSWORD";
    public const string ForgotPasswordReset = "FORGOT_PASSWORD_RESET";
    public const string AdminLockUser = "ADMIN_LOCK_USER";
    public const string AdminUnlockUser = "ADMIN_UNLOCK_USER";
    public const string RmResetCustomerPassword = "RM_RESET_CUSTOMER_PASSWORD";
    public const string SuperAdminLockAdmin = "SUPER_ADMIN_LOCK_ADMIN";
    public const string SuperAdminUnlockAdmin = "SUPER_ADMIN_UNLOCK_ADMIN";
    public const string SuperAdminDeleteAdmin = "SUPER_ADMIN_DELETE_ADMIN";
    public const string MaintenanceModeChanged = "MAINTENANCE_MODE_CHANGED";
}
