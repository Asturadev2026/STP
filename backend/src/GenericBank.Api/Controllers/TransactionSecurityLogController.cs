using System.Text;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/transaction-security-log")]
[Authorize(Roles = UserRoles.SuperAdmin)]
public class TransactionSecurityLogController : ControllerBase
{
    private readonly ITransactionSecurityLogRepository _repository;

    public TransactionSecurityLogController(ITransactionSecurityLogRepository repository)
    {
        _repository = repository;
    }

    [HttpGet]
    public async Task<IActionResult> GetLogs(
        [FromQuery] string? username, [FromQuery] string? status, [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo)
    {
        var filter = new TransactionSecurityLogFilter { Username = username, Status = status, DateFrom = dateFrom, DateTo = dateTo };
        return Ok(await _repository.GetLogsAsync(filter));
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? username, [FromQuery] string? status, [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo)
    {
        var filter = new TransactionSecurityLogFilter { Username = username, Status = status, DateFrom = dateFrom, DateTo = dateTo };
        var logs = await _repository.GetLogsAsync(filter, limit: 5000);
        var csv = new StringBuilder();
        csv.AppendLine("id,username,status,password,captcha,otp,security_question,device,geo,created_at");
        foreach (var log in logs)
        {
            csv.AppendLine($"{log.Id},{log.Username},{log.Status},{log.Password},{log.Captcha},{log.Otp},{log.SecurityQuestion},{log.Device},{log.Geo},{log.CreatedAt:O}");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", "transaction-security-log.csv");
    }
}
