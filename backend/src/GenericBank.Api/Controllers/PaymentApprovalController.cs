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
[Authorize(Roles = UserRoles.Rm)]
public class PaymentApprovalController : ControllerBase
{
    private readonly IPaymentApprovalService _approvalService;

    public PaymentApprovalController(IPaymentApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("pending")]
    public async Task<IActionResult> GetPending() => Ok(await _approvalService.GetPendingAsync());

    [HttpGet("{jobId:guid}/detail")]
    public async Task<IActionResult> GetDetail(Guid jobId)
    {
        var detail = await _approvalService.GetDetailAsync(jobId);
        return detail is null ? NotFound() : Ok(new { job = detail.Value.Job, rows = detail.Value.Rows, approval = detail.Value.Approval });
    }

    [HttpPost("{approvalId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid approvalId)
    {
        var (success, message) = await _approvalService.ApproveAsync(approvalId, CurrentUserId);
        return success ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }

    [HttpPost("{approvalId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid approvalId, [FromBody] RejectApprovalRequest request)
    {
        var (success, message) = await _approvalService.RejectAsync(approvalId, CurrentUserId, request.Reason);
        return success ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }
}
