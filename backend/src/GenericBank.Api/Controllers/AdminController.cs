using System.Security.Claims;
using GenericBank.Api.DTOs.Admin;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.Rm},{UserRoles.PaymentTeam}")]
public class AdminController : ControllerBase
{
    private readonly IAdminRepository _adminRepository;
    private readonly IChargeRepository _chargeRepository;
    private readonly IAuthService _authService;

    public AdminController(IAdminRepository adminRepository, IChargeRepository chargeRepository, IAuthService authService)
    {
        _adminRepository = adminRepository;
        _chargeRepository = chargeRepository;
        _authService = authService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role)!;

    /// <summary>
    /// RM sees only its customers ("Customer Management" in the original UI); Admin/SuperAdmin
    /// see RM/Transaction-Viewer staff by default ("Staff Members") unless a specific allowed
    /// role is requested. Either way the caller can never widen the query past what their role
    /// is allowed to manage — the role filter is intersected server-side, not trusted as-is.
    /// </summary>
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(
        [FromQuery] string? role, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] DateOnly? createdFrom, [FromQuery] DateOnly? createdTo)
    {
        string[] allowedRoles = CurrentRole switch
        {
            UserRoles.Rm => new[] { UserRoles.Customer },
            _ => new[] { UserRoles.Rm, UserRoles.PaymentTeam }
        };
        var roles = !string.IsNullOrEmpty(role) && allowedRoles.Contains(role) ? new[] { role } : allowedRoles;

        var filter = new UserListFilter { Roles = roles, Search = search, Status = status, CreatedFrom = createdFrom, CreatedTo = createdTo };
        return Ok(await _adminRepository.GetUsersAsync(filter));
    }

    [HttpGet("dashboard")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> GetDashboard() => Ok(await _adminRepository.GetStaffStatsAsync(new[] { UserRoles.Rm, UserRoles.PaymentTeam }));

    [HttpPost("users/{userId:guid}/lock")]
    public async Task<IActionResult> LockUser(Guid userId)
    {
        var guard = await EnsureManageableAsync(userId);
        if (guard is not null) return guard;
        var (success, message) = await _authService.LockAccountAsync(userId, CurrentUserId, CurrentRole);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("users/{userId:guid}/unlock")]
    public async Task<IActionResult> UnlockUser(Guid userId)
    {
        var guard = await EnsureManageableAsync(userId);
        if (guard is not null) return guard;
        var (success, message) = await _authService.UnlockAccountAsync(userId, CurrentUserId, CurrentRole);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("users/{userId:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid userId)
    {
        var guard = await EnsureManageableAsync(userId);
        if (guard is not null) return guard;
        var (success, message, _) = await _authService.ResetPasswordByAdminAsync(userId, CurrentUserId, CurrentRole);
        return Ok(new RegisterResponse(success, message));
    }

    /// <summary>An RM may only lock/unlock/reset-password for its own customers, never staff.</summary>
    private async Task<IActionResult?> EnsureManageableAsync(Guid targetUserId)
    {
        if (CurrentRole != UserRoles.Rm)
        {
            return null;
        }
        var target = await _authService.GetUserAsync(targetUserId);
        if (target is null || target.Role != UserRoles.Customer)
        {
            return Forbid();
        }
        return null;
    }

    [HttpGet("remittances")]
    public async Task<IActionResult> GetRemittances() => Ok(await _adminRepository.GetRemittancesAsync());

    [HttpGet("charges")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> GetCharges(
        [FromQuery] string? currency, [FromQuery] string? customerSegment, [FromQuery] string? chargeOption, [FromQuery] string? status)
    {
        var filter = new ChargeRuleFilter { Currency = currency, CustomerSegment = customerSegment, ChargeOption = chargeOption, Status = status };
        return Ok(await _chargeRepository.GetAllRulesAsync(filter));
    }

    [HttpGet("charges/history")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> GetChargeHistory() => Ok(await _chargeRepository.GetHistoryAsync());

    [HttpPost("charges")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> CreateCharge([FromBody] CreateChargeRuleRequest request)
    {
        var rule = new ChargeRule
        {
            Currency = request.Currency,
            CustomerSegment = request.CustomerSegment,
            ChargeOption = request.ChargeOption,
            CommissionFixedAmount = request.CommissionFixedAmount,
            CommissionPct = request.CommissionPct,
            CommissionMinAmount = request.CommissionMinAmount,
            CommissionMaxAmount = request.CommissionMaxAmount,
            SwiftFeeAmount = request.SwiftFeeAmount,
            OverseasFeeFixed = request.OverseasFeeFixed,
            OverseasFeePct = request.OverseasFeePct,
            OverseasFeeMin = request.OverseasFeeMin,
            IsPercentage = request.IsPercentage
        };
        var id = await _chargeRepository.CreateRuleAsync(rule, CurrentUserId);
        return Ok(new { success = true, id });
    }

    [HttpPut("charges/{ruleId:guid}/deactivate")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> DeactivateCharge(Guid ruleId)
    {
        await _chargeRepository.DeactivateRuleAsync(ruleId, CurrentUserId);
        return Ok(new ApiResult(true, "Charge rule deactivated."));
    }
}
