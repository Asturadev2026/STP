using System.Security.Claims;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.DocumentStorage;
using GenericBank.Api.Services.Llm;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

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
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DocumentsController> _logger;

    public DocumentsController(
        IBulkPaymentDocumentRepository documentRepository,
        IBulkPaymentJobRepository jobRepository,
        IDocumentStore documentStore,
        IServiceScopeFactory scopeFactory,
        ILogger<DocumentsController> logger)
    {
        _documentRepository = documentRepository;
        _jobRepository = jobRepository;
        _documentStore = documentStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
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

            // Advisory AI match check — images and PDFs only (the vision model can read PDFs
            // natively via OpenAI's own file input, but not other formats), and never blocks
            // the upload response. Fresh DI scope since this outlives the request's own scope.
            var isVerifiable = file.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true
                || string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase);
            var documentId = document.Id;
            var contentType = file.ContentType ?? "application/octet-stream";
            if (!isVerifiable)
            {
                const string skippedReason = "Not an image or PDF file — AI verification only supports those formats.";
                await _documentRepository.UpdateVerificationAsync(documentId, DocumentVerificationStatus.Skipped, null, skippedReason, null);
                // Keep the object we're about to return in sync with what was just written —
                // otherwise the upload response would show a stale PENDING status even though
                // the DB row was already updated to SKIPPED.
                document.AiVerificationStatus = DocumentVerificationStatus.Skipped;
                document.AiMatchReasoning = skippedReason;
            }
            else
            {
                TriggerVerification(documentId, storageKey, contentType, jobId);
            }
        }

        return Ok(created);
    }

    /// <summary>
    /// Re-runs the advisory AI match check against an already-uploaded document, overwriting its
    /// stored result. For correcting stale results after a scoring-prompt fix (e.g. a miscalibrated
    /// score from an earlier version of the verification prompt) without asking the customer to
    /// re-upload the file — the document itself hasn't changed, only how it's being judged.
    /// </summary>
    [HttpPost("{documentId:guid}/reverify")]
    [Authorize(Roles = $"{UserRoles.Rm},{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.PaymentTeam}")]
    public async Task<IActionResult> Reverify(Guid documentId)
    {
        var document = await _documentRepository.GetByIdAsync(documentId);
        if (document is null)
        {
            return NotFound();
        }
        if (document.AiVerificationStatus == DocumentVerificationStatus.Skipped)
        {
            return BadRequest(new ApiResult(false, "This file type isn't verifiable (images and PDFs only)."));
        }

        TriggerVerification(documentId, document.StorageKey, document.ContentType ?? "application/octet-stream", document.JobId);
        return Accepted(new ApiResult(true, "Re-verification queued."));
    }

    private void TriggerVerification(Guid documentId, string storageKey, string contentType, Guid jobId)
    {
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            try
            {
                var documentRepository = scope.ServiceProvider.GetRequiredService<IBulkPaymentDocumentRepository>();
                var jobRepository = scope.ServiceProvider.GetRequiredService<IBulkPaymentJobRepository>();
                var verificationService = scope.ServiceProvider.GetRequiredService<IDocumentVerificationService>();
                var documentStore = scope.ServiceProvider.GetRequiredService<IDocumentStore>();

                var fileStream = await documentStore.OpenReadAsync(storageKey);
                if (fileStream is null)
                {
                    await documentRepository.UpdateVerificationAsync(documentId, DocumentVerificationStatus.Failed, null, "Stored file could not be read back.", null);
                    return;
                }

                using var memoryStream = new MemoryStream();
                await using (fileStream)
                {
                    await fileStream.CopyToAsync(memoryStream);
                }

                var jobRows = await jobRepository.GetJobRowsAsync(jobId);
                var verificationRows = jobRows
                    .Select(r => new DocumentVerificationRow(r.BeneficiaryName, r.Amount, r.Currency, r.PurposeCode))
                    .ToList();

                var result = await verificationService.VerifyAsync(memoryStream.ToArray(), contentType, verificationRows);
                var status = result.MatchScore is null ? DocumentVerificationStatus.Failed : DocumentVerificationStatus.Complete;
                await documentRepository.UpdateVerificationAsync(
                    documentId, status, result.MatchScore, result.MatchReasoning, result.FabricationNote,
                    result.ExtractedBeneficiaryName, result.ExtractedAmount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background document verification failed for document {DocumentId}", documentId);
            }
        });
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
