using System.ComponentModel.DataAnnotations;

namespace GenericBank.Api.DTOs.Auth;

public record LoginRequest(
    [Required] string Username,
    [Required] string Password,
    [Required] Guid CaptchaId,
    [Required] string CaptchaAnswer);

public record LoginResponse(bool Success, string Message, Guid? PendingUserId);

public record VerifyOtpRequest(
    [Required] Guid UserId,
    [Required] string Code);

public record ResendOtpRequest([Required] Guid UserId);

public record RegisterRequest(
    [Required] string Username,
    string? FullName,
    [Required][EmailAddress] string Email,
    string? PhoneNumber,
    [Required] string Role,
    string? CustomerSegment,
    string? CoreBankingCustomerId);

public record RegisterCustomerRequest(
    [Required] string FullName,
    [Required] string RegistrationNumber,
    [Required][EmailAddress] string Email,
    string? PhoneNumber);

// Deliberately no temporary-password field: credentials for a new/reset account travel only
// via email (EmailTemplates.TemporaryPassword / PasswordResetByAdmin), never over this API
// response, so they never land in browser devtools, network logs, or on-screen.
public record RegisterResponse(bool Success, string Message);

public record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required] string NewPassword);

public record ForgotPasswordRequest([Required][EmailAddress] string Email);

public record MeResponse(
    Guid Id,
    string Username,
    string? FullName,
    string Email,
    string Role,
    bool FirstLogin,
    string? CustomerSegment);

public record ApiResult(bool Success, string Message);
