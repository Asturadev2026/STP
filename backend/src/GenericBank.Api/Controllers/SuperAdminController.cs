using System.Security.Claims;
using System.Text.Json;
using GenericBank.Api.Configuration;
using GenericBank.Api.DTOs.Admin;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/super-admin")]
[Authorize(Roles = UserRoles.SuperAdmin)]
public class SuperAdminController : ControllerBase
{
    private readonly ISystemConfigRepository _configRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IAuthService _authService;
    private readonly IAuthRepository _authRepository;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SuperAdminController> _logger;
    private readonly BankConfig _bankConfig;

    public SuperAdminController(
        ISystemConfigRepository configRepository,
        IAdminRepository adminRepository,
        IAuthService authService,
        IAuthRepository authRepository,
        IServiceScopeFactory scopeFactory,
        ILogger<SuperAdminController> logger,
        IOptions<BankConfig> bankConfig)
    {
        _configRepository = configRepository;
        _adminRepository = adminRepository;
        _authService = authService;
        _authRepository = authRepository;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _bankConfig = bankConfig.Value;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("config")]
    public async Task<IActionResult> GetConfig() => Ok(await _configRepository.GetAllAsync());

    [HttpPut("config")]
    public async Task<IActionResult> UpdateConfig([FromBody] UpdateSystemConfigRequest request)
    {
        await _configRepository.SetValueAsync(request.Key, JsonSerializer.Serialize(request.Value), CurrentUserId);
        return Ok(new ApiResult(true, "Configuration updated."));
    }

    [HttpPost("maintenance")]
    public async Task<IActionResult> SetMaintenance([FromBody] SetMaintenanceRequest request)
    {
        await _configRepository.SetValueAsync("maintenance_mode", JsonSerializer.Serialize(request.Enabled), CurrentUserId);
        if (request.Message is not null)
        {
            await _configRepository.SetValueAsync("maintenance_message", JsonSerializer.Serialize(request.Message), CurrentUserId);
        }

        await _authRepository.InsertAuditLogAsync(
            CurrentUserId, AuditActions.MaintenanceModeChanged, "SUCCESS",
            JsonSerializer.Serialize(new { enabled = request.Enabled, message = request.Message }), null);

        // Every active account gets notified — this is a system-wide event, not scoped to
        // one role, so it's a broadcast rather than something routed through NotifyRmsAsync
        // or similar role-targeted notification. Backgrounded (fresh DI scope) so the toggle
        // itself responds immediately instead of blocking on N sequential real SMTP sends.
        var subject = request.Enabled
            ? $"{_bankConfig.DisplayName}: maintenance mode enabled"
            : $"{_bankConfig.DisplayName}: maintenance mode disabled";
        var body = EmailTemplates.MaintenanceModeChanged(_bankConfig.DisplayName, request.Enabled, request.Message);
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            try
            {
                var adminRepository = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
                var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
                foreach (var email in await adminRepository.GetAllActiveUserEmailsAsync())
                {
                    await emailSender.SendAsync(email, subject, body);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background maintenance-mode broadcast failed");
            }
        });

        return Ok(new ApiResult(true, request.Enabled ? "Maintenance mode enabled." : "Maintenance mode disabled."));
    }

    /// <summary>Defaults to ADMIN — matching the "who did I create" hierarchy — but a
    /// SuperAdmin may look up any staff role via the query param.</summary>
    [HttpGet("admins")]
    public async Task<IActionResult> GetAdmins(
        [FromQuery] string? role, [FromQuery] string? search, [FromQuery] string? status)
    {
        var roles = !string.IsNullOrEmpty(role)
            ? new[] { role }
            : new[] { UserRoles.Admin };
        var filter = new UserListFilter { Roles = roles, Search = search, Status = status };
        return Ok(await _adminRepository.GetUsersAsync(filter));
    }

    [HttpPost("admins/{userId:guid}/lock")]
    public async Task<IActionResult> LockAdmin(Guid userId)
    {
        var (success, message) = await _authService.LockAccountAsync(userId, CurrentUserId, UserRoles.SuperAdmin);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("admins/{userId:guid}/unlock")]
    public async Task<IActionResult> UnlockAdmin(Guid userId)
    {
        var (success, message) = await _authService.UnlockAccountAsync(userId, CurrentUserId, UserRoles.SuperAdmin);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("admins/{userId:guid}/reset-password")]
    public async Task<IActionResult> ResetAdminPassword(Guid userId)
    {
        var (success, message, _) = await _authService.ResetPasswordByAdminAsync(userId, CurrentUserId, UserRoles.SuperAdmin);
        return Ok(new RegisterResponse(success, message));
    }

    [HttpDelete("admins/{userId:guid}")]
    public async Task<IActionResult> DeleteAdmin(Guid userId)
    {
        await _adminRepository.DeleteUserAsync(userId);
        await _authRepository.InsertAuditLogAsync(CurrentUserId, AuditActions.SuperAdminDeleteAdmin, "SUCCESS", JsonSerializer.Serialize($"Deleted user {userId}."), null);
        return Ok(new ApiResult(true, "User deleted."));
    }
}
