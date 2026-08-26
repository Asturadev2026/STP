using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/system-dashboard")]
[Authorize(Roles = UserRoles.SuperAdmin)]
public class SystemDashboardController : ControllerBase
{
    private readonly IDbConnectionFactory _factory;

    public SystemDashboardController(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        using var conn = _factory.CreateConnection();

        var usersByRole = await conn.QueryAsync("SELECT role, COUNT(*) AS count FROM users GROUP BY role");
        var jobsByStatus = await conn.QueryAsync("SELECT status, COUNT(*) AS count FROM bulk_payment_jobs GROUP BY status");
        var pendingApprovals = await conn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM payment_approvals WHERE status = 'PENDING'");
        var latestHealth = await conn.QueryAsync(
            @"SELECT DISTINCT ON (component) component, status, latency_ms, checked_at
              FROM system_health ORDER BY component, checked_at DESC");

        return Ok(new
        {
            usersByRole,
            jobsByStatus,
            pendingApprovals,
            latestHealth
        });
    }
}
