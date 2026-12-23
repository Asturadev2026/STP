using System.Security.Claims;
using System.Text.Json;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.DTOs.Inward;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.Inward;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/inward")]
[Authorize]
public class InwardController : ControllerBase
{
    private const string AdminRoles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}";
    private const string ViewRoles = $"{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.PaymentTeam}";

    private readonly IInwardService _service;
    private readonly IInwardRepository _repo;
    private readonly ICoreBankingProvider _coreBanking;

    public InwardController(IInwardService service, IInwardRepository repo, ICoreBankingProvider coreBanking)
    {
        _service = service; _repo = repo; _coreBanking = coreBanking;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentActor => User.Identity?.Name ?? "unknown";

    // ---- Admin: submit + simulator ---------------------------------------------------------

    [HttpGet("customers")]
    [Authorize(Roles = AdminRoles)]
    public async Task<IActionResult> GetCustomers()
    {
        var result = new List<object>();
        foreach (var c in await _repo.GetCustomerOptionsAsync())
        {
            // Accounts are created on demand in the mock core banking, so a brand-new customer
            // who has never opened the app still gets their standard accounts here.
            var accounts = await _coreBanking.GetCustomerAccountsAsync(c.CoreBankingCustomerId);
            result.Add(new
            {
                username = c.Username,
                full_name = string.IsNullOrWhiteSpace(c.FullName) ? c.Username : c.FullName,
                accounts = accounts.Select(a => new { account_id = a.AccountId, iban = a.Iban, currency = a.Currency })
            });
        }
        return Ok(result);
    }

    [HttpPost("payments")]
    [Authorize(Roles = AdminRoles)]
    public async Task<IActionResult> Submit([FromBody] SubmitInwardRequest request)
    {
        var (ok, message, id) = await _service.SubmitAsync(request, CurrentUserId, CurrentActor);
        return ok ? Ok(new { success = true, message, payment_id = id }) : BadRequest(new ApiResult(false, message));
    }

    [HttpGet("awaiting-cover")]
    [Authorize(Roles = AdminRoles)]
    public async Task<IActionResult> AwaitingCover() =>
        Ok((await _repo.ListPaymentsAsync("AWAITING_COVER")).Select(ToListItem));

    [HttpPost("simulator/build")]
    [Authorize(Roles = AdminRoles)]
    public async Task<IActionResult> BuildCover([FromBody] BuildCoverRequest request)
    {
        var (ok, message, text) = await _service.BuildCoverAsync(request);
        return ok ? Ok(new { message_text = text }) : BadRequest(new ApiResult(false, message));
    }

    [HttpPost("simulator/send")]
    [Authorize(Roles = AdminRoles)]
    public async Task<IActionResult> SendCover([FromBody] SendCoverRequest request)
    {
        var (ok, message, results) = await _service.SendCoverAsync(request, CurrentActor);
        return ok
            ? Ok(new { success = true, message, results = results.Select(r => new { reference = r.Reference, outcome = r.Outcome, message = r.Message, payment_status = r.PaymentStatus }) })
            : BadRequest(new ApiResult(false, message));
    }

    // ---- Lists and detail (Admin + Payment Team) -------------------------------------------

    [HttpGet("payments")]
    [Authorize(Roles = ViewRoles)]
    public async Task<IActionResult> List([FromQuery] string? status) =>
        Ok((await _repo.ListPaymentsAsync(string.IsNullOrWhiteSpace(status) ? null : status)).Select(ToListItem));

    [HttpGet("payments/{id:guid}")]
    [Authorize(Roles = ViewRoles)]
    public async Task<IActionResult> Detail(Guid id)
    {
        // The three queries are independent, so run them together instead of one round trip after another.
        var pTask = _repo.GetPaymentAsync(id);
        var coverTask = _repo.GetLatestCoverAsync(id);
        var eventsTask = _repo.GetEventsAsync(id);
        await Task.WhenAll(pTask, coverTask, eventsTask);
        var p = pTask.Result;
        if (p is null) return NotFound();
        var cover = coverTask.Result;
        var events = eventsTask.Result;
        return Ok(new
        {
            payment = ToDetail(p),
            cover = cover is null ? null : new
            {
                message_type = cover.MessageType, cover_reference = cover.CoverReference, related_reference = cover.RelatedReference,
                amount = cover.Amount, currency = cover.Currency, value_date = cover.ValueDate.ToString("yyyy-MM-dd"),
                raw_text = cover.RawText, received_at = cover.ReceivedAt
            },
            events = events.Select(e => new { event_name = e.Event, details = e.Details, actor = e.Actor, created_at = e.CreatedAt })
        });
    }

    // ---- Payment Team decisions ------------------------------------------------------------

    [HttpPost("payments/{id:guid}/approve")]
    [Authorize(Roles = UserRoles.PaymentTeam)]
    public async Task<IActionResult> Approve(Guid id)
    {
        var (ok, message) = await _service.ApproveAsync(id, CurrentUserId, CurrentActor);
        return ok ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }

    [HttpPost("payments/{id:guid}/reject")]
    [Authorize(Roles = UserRoles.PaymentTeam)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] InwardRejectRequest request)
    {
        var (ok, message) = await _service.RejectAsync(id, CurrentUserId, CurrentActor, request.Reason);
        return ok ? Ok(new ApiResult(true, message)) : BadRequest(new ApiResult(false, message));
    }

    // ---- Mapping ---------------------------------------------------------------------------

    private static object ToListItem(InwardPayment p) => new
    {
        id = p.Id, reference = p.Reference, value_date = p.ValueDate.ToString("yyyy-MM-dd"), currency = p.Currency, amount = p.Amount,
        sender_name = p.SenderName, beneficiary_name = p.BeneficiaryName, beneficiary_account = p.BeneficiaryAccount,
        status = p.Status, name_score = p.NameScore, created_at = p.CreatedAt
    };

    private static object ToDetail(InwardPayment p) => new
    {
        id = p.Id, reference = p.Reference, value_date = p.ValueDate.ToString("yyyy-MM-dd"), currency = p.Currency, amount = p.Amount,
        sender_name = p.SenderName, sender_country = p.SenderCountry, sender_bank_bic = p.SenderBankBic,
        beneficiary_account = p.BeneficiaryAccount, beneficiary_name = p.BeneficiaryName, purpose = p.Purpose, charges = p.Charges,
        mt103_text = p.Mt103Text, status = p.Status, credited_account_id = p.CreditedAccountId, posting_ref = p.PostingRef,
        name_score = p.NameScore,
        name_reasons = Parse<List<string>>(p.NameReasons) ?? new(),
        checks = (Parse<List<CheckResult>>(p.CheckResults) ?? new()).Select(c => new { check = c.Check, passed = c.Passed, detail = c.Detail }),
        review_reasons = Parse<List<string>>(p.ReviewReasons) ?? new(),
        decided_by = p.DecidedByName, decided_at = p.DecidedAt, rejection_reason = p.RejectionReason, created_at = p.CreatedAt
    };

    private static T? Parse<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch { return null; }
    }
}
