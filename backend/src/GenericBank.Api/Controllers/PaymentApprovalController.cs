using System.Security.Claims;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/payment-approvals")]
[Authorize]
public class PaymentApprovalController : ControllerBase
{
    private const string StaffRoles = $"{UserRoles.Rm},{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.PaymentTeam}";

    private readonly IPaymentApprovalService _approvalService;

    public PaymentApprovalController(IPaymentApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("pending")]
    [Authorize(Roles = UserRoles.Rm)]
    public async Task<IActionResult> GetPending() => Ok(await _approvalService.GetPendingAsync());

    // Broader than the actions below — RM/Admin/SuperAdmin/PaymentTeam can all view a job's
    // detail (e.g. from the Remittances ledger's "View" action), not just the RM who could
    // action it.
    [HttpGet("{jobId:guid}/detail")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> GetDetail(Guid jobId)
    {
        var detail = await _approvalService.GetDetailAsync(jobId);
        return detail is null ? NotFound() : Ok(new { job = detail.Value.Job, rows = detail.Value.Rows, approval = detail.Value.Approval });
    }

    [HttpPost("{approvalId:guid}/approve")]
    [Authorize(Roles = UserRoles.Rm)]
    public async Task<IActionResult> Approve(Guid approvalId, [FromBody] ApproveApprovalRequest? request = null)
    {
        var (success, message) = await _approvalService.ApproveAsync(approvalId, CurrentUserId, request?.DecisionCode, request?.Explanation);
        return success ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }

    [HttpPost("{approvalId:guid}/reject")]
    [Authorize(Roles = UserRoles.Rm)]
    public async Task<IActionResult> Reject(Guid approvalId, [FromBody] RejectApprovalRequest request)
    {
        var (success, message) = await _approvalService.RejectAsync(approvalId, CurrentUserId, request.Reason, request.DecisionCode);
        return success ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }

    [HttpPost("{approvalId:guid}/escalate")]
    [Authorize(Roles = UserRoles.Rm)]
    public async Task<IActionResult> Escalate(Guid approvalId, [FromBody] EscalateApprovalRequest request)
    {
        var (success, message) = await _approvalService.EscalateAsync(approvalId, CurrentUserId, request.Note);
        return success ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }
}
