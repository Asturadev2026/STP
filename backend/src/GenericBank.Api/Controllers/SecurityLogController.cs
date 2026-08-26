using System.Text;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/security")]
[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.PaymentTeam}")]
public class SecurityLogController : ControllerBase
{
    private readonly ISecurityLogRepository _securityLogRepository;

    public SecurityLogController(ISecurityLogRepository securityLogRepository)
    {
        _securityLogRepository = securityLogRepository;
    }

    [HttpGet("actions")]
    public IActionResult GetActionTypes() => Ok(new[]
    {
        AuditActions.Login, AuditActions.Logout, AuditActions.OtpVerify, AuditActions.OtpResend,
        AuditActions.UserRegistration, AuditActions.ChangePassword, AuditActions.ResetPassword,
        AuditActions.ForgotPasswordReset,
        AuditActions.AdminLockUser, AuditActions.AdminUnlockUser, AuditActions.RmResetCustomerPassword,
        AuditActions.SuperAdminLockAdmin, AuditActions.SuperAdminUnlockAdmin, AuditActions.SuperAdminDeleteAdmin,
        AuditActions.MaintenanceModeChanged
    });

    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs(
        [FromQuery] string? username, [FromQuery] string? action, [FromQuery] string? status,
        [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo)
    {
        var filter = new AuditLogFilter { Username = username, Action = action, Status = status, DateFrom = dateFrom, DateTo = dateTo };
        return Ok(await _securityLogRepository.GetLogsAsync(filter));
    }

    [HttpGet("logs/summary")]
    public async Task<IActionResult> GetTodaySummary()
    {
        var logs = await _securityLogRepository.GetLogsAsync(new AuditLogFilter { TodayOnly = true }, limit: 5000);
        var summary = logs.GroupBy(l => l.ActionStatus).Select(g => new { status = g.Key, count = g.Count() });
        var byAction = logs.GroupBy(l => l.Action).Select(g => new { action = g.Key, count = g.Count() });
        return Ok(new { total = logs.Count, byStatus = summary, byAction });
    }

    [HttpGet("logs/export")]
    public async Task<IActionResult> ExportLogs(
        [FromQuery] string? username, [FromQuery] string? action, [FromQuery] string? status,
        [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo)
    {
        var filter = new AuditLogFilter { Username = username, Action = action, Status = status, DateFrom = dateFrom, DateTo = dateTo };
        var logs = await _securityLogRepository.GetLogsAsync(filter, limit: 5000);
        var csv = new StringBuilder();
        csv.AppendLine("id,username,action,status,ip_address,created_at");
        foreach (var log in logs)
        {
            csv.AppendLine($"{log.Id},{log.Username},{log.Action},{log.ActionStatus},{log.IpAddress},{log.CreatedAt:O}");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", "security-logs.csv");
    }
}
