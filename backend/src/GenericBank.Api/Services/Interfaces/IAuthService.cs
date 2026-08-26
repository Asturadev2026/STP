using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;

namespace GenericBank.Api.Services.Interfaces;

public interface IAuthService
{
    Task<(bool Success, string Message, Guid? UserId)> LoginAsync(string username, string password, string? ip);
    Task<(bool Success, string Message, string? Token, User? User)> VerifyOtpAsync(Guid userId, string code);
    Task<(bool Success, string Message)> ResendOtpAsync(Guid userId);
    Task<(bool Success, string Message, string? TemporaryPassword)> RegisterAsync(RegisterRequest request, Guid createdBy, string creatorRole);
    Task<(bool Success, string Message, string? TemporaryPassword)> RegisterCustomerAsync(RegisterCustomerRequest request, Guid createdBy);
    Task<(bool Success, string Message)> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword);
    Task<(bool Success, string Message)> ForgotPasswordAsync(string email);
    Task<(bool Success, string Message)> UnlockAccountAsync(Guid userId, Guid actorId, string actorRole);
    Task<(bool Success, string Message)> LockAccountAsync(Guid userId, Guid actorId, string actorRole);
    Task<(bool Success, string Message, string? TemporaryPassword)> ResetPasswordByAdminAsync(Guid userId, Guid actorId, string actorRole);
    Task<User?> GetUserAsync(Guid userId);
}
