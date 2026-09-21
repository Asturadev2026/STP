namespace GenericBank.Api.Services.Llm;

/// <summary>One beneficiary row from the job a document was uploaded against — the real facts
/// the model compares the document's content to.</summary>
public record DocumentVerificationRow(string BeneficiaryName, decimal Amount, string Currency, string? PurposeCode);

public record DocumentVerificationResult(
    /// <summary>0-100: how well the document's extracted content (amount, party, description)
    /// matches one of the supplied transaction rows. Null if verification failed.</summary>
    int? MatchScore,
    /// <summary>1-3 sentence explanation of the score, naming the row it best matches (or why
    /// it doesn't clearly match any of them).</summary>
    string MatchReasoning,
    /// <summary>Best-effort, explicitly-hedged note on visual authenticity — never a precise
    /// forensic percentage, since that's not something a general vision model can reliably
    /// determine. Advisory only.</summary>
    string FabricationNote,
    /// <summary>The payee/beneficiary name as the document itself states it — shown next to the
    /// transaction's real beneficiary name so a reviewer can compare them at a glance, not just
    /// take the reasoning paragraph's word for it.</summary>
    string? ExtractedBeneficiaryName,
    /// <summary>The amount (with currency) as the document itself states it, e.g. "EUR 1250.00".</summary>
    string? ExtractedAmount);

/// <summary>
/// Advisory AI check on an uploaded bulk-payment supporting document (invoice/receipt/etc.):
/// does its content plausibly match one of the transaction's beneficiary rows, and does
/// anything about it look off. This never gates approve/reject — it's a head start for the RM's
/// own review, surfaced alongside the document, not a replacement for it.
/// </summary>
public interface IDocumentVerificationService
{
    Task<DocumentVerificationResult> VerifyAsync(byte[] fileBytes, string contentType, IReadOnlyList<DocumentVerificationRow> rows);
}
