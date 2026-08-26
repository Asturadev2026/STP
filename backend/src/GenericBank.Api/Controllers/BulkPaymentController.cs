using System.Security.Claims;
using System.Text.Json;
using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/bulk-payment")]
[Authorize]
public class BulkPaymentController : ControllerBase
{
    private readonly IBulkPaymentService _bulkPaymentService;
    private readonly IAuthService _authService;

    public BulkPaymentController(IBulkPaymentService bulkPaymentService, IAuthService authService)
    {
        _bulkPaymentService = bulkPaymentService;
        _authService = authService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts()
    {
        var user = await _authService.GetUserAsync(CurrentUserId);
        if (user?.CoreBankingCustomerId is null)
        {
            return BadRequest(new { success = false, message = "No core-banking customer profile linked to this user." });
        }
        var accounts = await _bulkPaymentService.GetAccountsAsync(user.CoreBankingCustomerId);
        return Ok(accounts);
    }

    [HttpGet("fx-rates")]
    public async Task<IActionResult> GetFxRates() => Ok(await _bulkPaymentService.GetFxRatesAsync());

    [HttpGet("dropdowns")]
    public async Task<IActionResult> GetDropdowns() => Ok(await _bulkPaymentService.GetDropdownsAsync());

    [HttpPost("submit")]
    [EnableRateLimiting("bulk_payment")]
    public async Task<IActionResult> Submit([FromBody] SubmitBulkPaymentRequest request)
    {
        var user = await _authService.GetUserAsync(CurrentUserId);
        if (user?.CoreBankingCustomerId is null)
        {
            return BadRequest(new SubmitBulkPaymentResponse(false, "No core-banking customer profile linked to this user.", null));
        }

        var result = await _bulkPaymentService.SubmitJobAsync(
            CurrentUserId, user.CoreBankingCustomerId, user.CustomerSegment ?? "RETAIL", request);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("status/{jobId:guid}")]
    public async Task<IActionResult> GetStatus(Guid jobId)
    {
        var status = await _bulkPaymentService.GetStatusAsync(jobId, CurrentUserId);
        return status is null ? NotFound() : Ok(status);
    }

    [HttpGet("my-payments")]
    public async Task<IActionResult> GetMyPayments() => Ok(await _bulkPaymentService.GetMyPaymentsAsync(CurrentUserId));

    [HttpGet("draft")]
    public async Task<IActionResult> GetDraft()
    {
        var payload = await _bulkPaymentService.GetDraftAsync(CurrentUserId);
        return Ok(new { payload = payload is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(payload) });
    }

    [HttpPut("draft")]
    public async Task<IActionResult> SaveDraft([FromBody] SaveDraftRequest request)
    {
        await _bulkPaymentService.SaveDraftAsync(CurrentUserId, JsonSerializer.Serialize(request.Payload));
        return Ok(new { success = true });
    }

    [HttpDelete("draft")]
    public async Task<IActionResult> DeleteDraft()
    {
        await _bulkPaymentService.DeleteDraftAsync(CurrentUserId);
        return Ok(new { success = true });
    }
}
