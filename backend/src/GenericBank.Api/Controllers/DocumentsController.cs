using System.Security.Claims;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.DocumentStorage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

/// <summary>
/// Supporting documents attached to a bulk payment job. A customer uploads them for their own
/// job; RM/Admin/SuperAdmin/PaymentTeam can view and download any job's documents (mirrors who
/// can already see the remittance ledger) via the job-scoped list or the staff-wide list used
/// by the Remittances page's "Documents" tab.
/// </summary>
[ApiController]
[Route("api/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private static readonly string[] StaffRoles =
        { UserRoles.Rm, UserRoles.Admin, UserRoles.SuperAdmin, UserRoles.PaymentTeam };

    private const long MaxFileSizeBytes = 15 * 1024 * 1024;

    private readonly IBulkPaymentDocumentRepository _documentRepository;
    private readonly IBulkPaymentJobRepository _jobRepository;
    private readonly IDocumentStore _documentStore;

    public DocumentsController(
        IBulkPaymentDocumentRepository documentRepository,
        IBulkPaymentJobRepository jobRepository,
        IDocumentStore documentStore)
    {
        _documentRepository = documentRepository;
        _jobRepository = jobRepository;
        _documentStore = documentStore;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    [HttpPost("jobs/{jobId:guid}")]
    [Authorize(Roles = UserRoles.Customer)]
    [RequestSizeLimit(60 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid jobId, [FromForm] List<IFormFile> files)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        if (job is null || job.UserId != CurrentUserId)
        {
            return NotFound();
        }
        if (files is null || files.Count == 0)
        {
            return BadRequest(new ApiResult(false, "No files provided."));
        }

        var created = new List<BulkPaymentDocument>();
        foreach (var file in files)
        {
            if (file.Length == 0 || file.Length > MaxFileSizeBytes)
            {
                return BadRequest(new ApiResult(false, $"'{file.FileName}' is empty or exceeds the 15MB per-file limit."));
            }

            var storageKey = $"{jobId}/{Guid.NewGuid():N}_{Path.GetFileName(file.FileName)}";
            await using (var stream = file.OpenReadStream())
            {
                await _documentStore.SaveAsync(storageKey, stream);
            }

            var document = new BulkPaymentDocument
            {
                JobId = jobId,
                FileName = file.FileName,
                FileSize = file.Length,
                ContentType = file.ContentType,
                StorageBackend = "local",
                StorageKey = storageKey,
                UploadedBy = CurrentUserId,
                UploadedAt = DateTimeOffset.UtcNow
            };
            document.Id = await _documentRepository.InsertAsync(document);
            created.Add(document);
        }

        return Ok(created);
    }

    [HttpGet("jobs/{jobId:guid}")]
    public async Task<IActionResult> GetForJob(Guid jobId)
    {
        var job = await _jobRepository.GetJobByIdAsync(jobId);
        if (job is null)
        {
            return NotFound();
        }
        if (!CanAccessJob(job))
        {
            return Forbid();
        }

        return Ok(await _documentRepository.GetByJobIdAsync(jobId));
    }

    [HttpGet("{documentId:guid}/download")]
    public async Task<IActionResult> Download(Guid documentId)
    {
        var document = await _documentRepository.GetByIdAsync(documentId);
        if (document is null)
        {
            return NotFound();
        }

        var job = await _jobRepository.GetJobByIdAsync(document.JobId);
        if (job is null || !CanAccessJob(job))
        {
            return job is null ? NotFound() : Forbid();
        }

        var stream = await _documentStore.OpenReadAsync(document.StorageKey);
        if (stream is null)
        {
            return NotFound();
        }

        return File(stream, document.ContentType ?? "application/octet-stream", document.FileName);
    }

    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Rm},{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.PaymentTeam}")]
    public async Task<IActionResult> GetAll() => Ok(await _documentRepository.GetAllAsync());

    private bool CanAccessJob(BulkPaymentJob job) =>
        (CurrentRole == UserRoles.Customer && job.UserId == CurrentUserId) || StaffRoles.Contains(CurrentRole);
}
