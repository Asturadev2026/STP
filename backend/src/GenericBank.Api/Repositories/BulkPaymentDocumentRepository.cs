using Dapper;
using GenericBank.Api.Configuration;
using GenericBank.Api.DTOs.BulkPayment;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Repositories;

public class BulkPaymentDocumentRepository : IBulkPaymentDocumentRepository
{
    private readonly IDbConnectionFactory _factory;

    public BulkPaymentDocumentRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<Guid> InsertAsync(BulkPaymentDocument document)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<Guid>(
            @"INSERT INTO bulk_payment_documents
                (job_id, row_index, remittance_id, file_name, file_size, content_type, storage_backend, storage_key, uploaded_by)
              VALUES
                (@JobId, @RowIndex, @RemittanceId, @FileName, @FileSize, @ContentType, @StorageBackend, @StorageKey, @UploadedBy)
              RETURNING id",
            document);
    }

    public async Task<IReadOnlyList<BulkPaymentDocument>> GetByJobIdAsync(Guid jobId)
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<BulkPaymentDocument>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", row_index AS ""RowIndex"", remittance_id AS ""RemittanceId"",
                     file_name AS ""FileName"", file_size AS ""FileSize"", content_type AS ""ContentType"",
                     storage_backend AS ""StorageBackend"", storage_key AS ""StorageKey"",
                     uploaded_by AS ""UploadedBy"", uploaded_at AS ""UploadedAt"",
                     ai_verification_status AS ""AiVerificationStatus"", ai_match_score AS ""AiMatchScore"",
                     ai_match_reasoning AS ""AiMatchReasoning"", ai_fabrication_note AS ""AiFabricationNote"",
                     ai_extracted_beneficiary_name AS ""AiExtractedBeneficiaryName"",
                     ai_extracted_amount AS ""AiExtractedAmount"", ai_verified_at AS ""AiVerifiedAt""
              FROM bulk_payment_documents WHERE job_id = @JobId ORDER BY uploaded_at DESC",
            new { JobId = jobId });
        return results.ToList();
    }

    public async Task<BulkPaymentDocument?> GetByIdAsync(Guid documentId)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<BulkPaymentDocument>(
            @"SELECT id AS ""Id"", job_id AS ""JobId"", row_index AS ""RowIndex"", remittance_id AS ""RemittanceId"",
                     file_name AS ""FileName"", file_size AS ""FileSize"", content_type AS ""ContentType"",
                     storage_backend AS ""StorageBackend"", storage_key AS ""StorageKey"",
                     uploaded_by AS ""UploadedBy"", uploaded_at AS ""UploadedAt"",
                     ai_verification_status AS ""AiVerificationStatus"", ai_match_score AS ""AiMatchScore"",
                     ai_match_reasoning AS ""AiMatchReasoning"", ai_fabrication_note AS ""AiFabricationNote"",
                     ai_extracted_beneficiary_name AS ""AiExtractedBeneficiaryName"",
                     ai_extracted_amount AS ""AiExtractedAmount"", ai_verified_at AS ""AiVerifiedAt""
              FROM bulk_payment_documents WHERE id = @DocumentId",
            new { DocumentId = documentId });
    }

    public async Task<IReadOnlyList<DocumentListItem>> GetAllAsync()
    {
        using var conn = _factory.CreateConnection();
        var results = await conn.QueryAsync<DocumentListItem>(
            @"SELECT d.id AS ""Id"", d.job_id AS ""JobId"", u.username AS ""Username"", d.file_name AS ""FileName"",
                     d.file_size AS ""FileSize"", d.content_type AS ""ContentType"", d.uploaded_at AS ""UploadedAt"",
                     j.status AS ""JobStatus"", j.currency AS ""JobCurrency"",
                     d.ai_verification_status AS ""AiVerificationStatus"", d.ai_match_score AS ""AiMatchScore"",
                     d.ai_match_reasoning AS ""AiMatchReasoning"", d.ai_fabrication_note AS ""AiFabricationNote"",
                     d.ai_extracted_beneficiary_name AS ""AiExtractedBeneficiaryName"",
                     d.ai_extracted_amount AS ""AiExtractedAmount""
              FROM bulk_payment_documents d
              JOIN bulk_payment_jobs j ON j.id = d.job_id
              JOIN users u ON u.id = j.user_id
              ORDER BY d.uploaded_at DESC");
        return results.ToList();
    }

    public async Task UpdateVerificationAsync(
        Guid documentId, string status, int? matchScore, string? matchReasoning, string? fabricationNote,
        string? extractedBeneficiaryName = null, string? extractedAmount = null)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(
            @"UPDATE bulk_payment_documents
              SET ai_verification_status = @Status, ai_match_score = @MatchScore,
                  ai_match_reasoning = @MatchReasoning, ai_fabrication_note = @FabricationNote,
                  ai_extracted_beneficiary_name = @ExtractedBeneficiaryName, ai_extracted_amount = @ExtractedAmount,
                  ai_verified_at = now()
              WHERE id = @DocumentId",
            new
            {
                DocumentId = documentId, Status = status, MatchScore = matchScore, MatchReasoning = matchReasoning,
                FabricationNote = fabricationNote, ExtractedBeneficiaryName = extractedBeneficiaryName, ExtractedAmount = extractedAmount
            });
    }
}
