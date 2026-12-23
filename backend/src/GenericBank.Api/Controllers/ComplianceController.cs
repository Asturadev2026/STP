using System.Text.Json;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

/// <summary>Compliance view for the RM: every flagged payment with the full evidence.</summary>
[ApiController]
[Route("api/compliance")]
[Authorize(Roles = UserRoles.Rm)]
public class ComplianceController : ControllerBase
{
    private readonly IComplianceRepository _repo;
    public ComplianceController(IComplianceRepository repo) { _repo = repo; }

    [HttpGet("stats")]
    public async Task<IActionResult> Stats() => Ok(await _repo.GetStatsAsync());

    [HttpGet("cases")]
    public async Task<IActionResult> Cases([FromQuery] string? status) =>
        Ok(await _repo.ListCasesAsync(string.IsNullOrWhiteSpace(status) ? null : status));

    [HttpGet("decision-codes")]
    public async Task<IActionResult> DecisionCodes() => Ok(await _repo.GetDecisionCodesAsync());

    [HttpGet("rules")]
    public async Task<IActionResult> Rules() => Ok(await _repo.GetRulesAsync());

    /// <summary>Case plus per-row screening evidence. Returns case = null for a clean payment.</summary>
    [HttpGet("cases/{jobId:guid}")]
    public async Task<IActionResult> Detail(Guid jobId)
    {
        var caseTask = _repo.GetCaseAsync(jobId);
        var screeningsTask = _repo.GetScreeningsAsync(jobId);
        await Task.WhenAll(caseTask, screeningsTask);
        var c = caseTask.Result;
        var screenings = screeningsTask.Result;
        object Json(string s) => JsonSerializer.Deserialize<JsonElement>(s);
        return Ok(new
        {
            @case = c,
            rows = screenings.Select(s => new
            {
                s.RowIndex, s.ScreenedName, s.ScreenedCountry, s.Amount, s.Currency,
                s.WcStatus, s.WcTopScore, wc_matches = Json(s.WcMatches),
                s.AmlScore, s.AmlBand, s.AmlStatus, triggered = Json(s.Triggered), s.ScreenedAt
            })
        });
    }
}
