using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GenericBank.Api.Configuration;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services.Llm;

public class OpenAiDocumentVerificationService : IDocumentVerificationService
{
    private const string SystemPrompt = """
        You review a supporting document (an invoice, receipt, or similar) a bank customer
        attached to a bulk payment, to give the reviewing staff member a head start — you are
        NOT making the approve/reject decision yourself.

        You will be given: (1) the document image or PDF, and (2) a JSON list of this payment
        batch's beneficiary rows (name, amount, currency, purpose). Read the document, extract
        what it actually says (amount, currency, party names, description of goods/services,
        date), and compare that against the supplied rows.

        Be critical, not accommodating. This is a financial control, not a courtesy check — do
        not round a partial or superficial match up to a high score just because it's in the
        right ballpark, and don't soften a real discrepancy into vague language: name it
        explicitly (e.g. "document states USD 83,425.20 vs the row's USD 80,000.00, a ~4%
        difference") rather than just saying amounts "don't match."

        Being critical means being PRECISE, not binary. The score must reflect the DEGREE of
        match, not just whether it's perfect — a document that clearly documents the same
        transaction but with one field off is a partial match, not a non-match, and should NOT
        score the same as a document that has nothing to do with the transaction. Use the full
        0-100 range:
        - 90-100: every field lines up closely (trivial rounding aside).
        - 60-89: the core identity matches (same beneficiary/party, same currency) but one
              secondary detail is off, e.g. a modest amount gap (roughly under 10%) or an
              unstated-but-plausible purpose.
        - 30-59: partial overlap — e.g. correct beneficiary but a large or unexplained amount
              gap, or correct amount but an unclear/different party.
        - 1-29: only a weak or superficial resemblance (e.g. matching currency alone).
        - 0: reserved ONLY for a document that appears unrelated to any of the supplied rows
              entirely (wrong party, wrong transaction, blank/unreadable, or a completely
              different amount and party). Never use 0 solely because one field doesn't match
              exactly while others do — that is a partial match, not a non-match.

        If you're uncertain how to weigh a discrepancy, score toward the lower end of the
        appropriate band above rather than jumping to 0.

        Work it out in this exact order — extract first, reason second (compute the actual
        percentage difference for any amount gap, e.g. "83,425.20 vs 80,000.00 is a ~4.3%
        difference" — don't eyeball it as "significant" or "minor" without the number), and only
        THEN commit to a score consistent with your own reasoning and the rubric above. The JSON
        field order below is deliberate — fill fields in the order they appear, since the score
        must follow from the reasoning that precedes it, not the other way around.

        Respond with ONLY a JSON object, no other text, matching exactly this shape:
        {
          "extracted_beneficiary_name": "<the payee/beneficiary name exactly as the document
              states it, or null if the document doesn't clearly state one>",
          "extracted_amount": "<the amount with currency exactly as the document states it, e.g.
              'EUR 1250.00', or null if the document doesn't clearly state one>",
          "match_reasoning": "<1-3 sentences: which row it best matches and why, or why it
              doesn't clearly match any of them — cite the specific values you compared, state the
              computed percentage difference for any amount gap, and name any discrepancy
              explicitly rather than glossing over it>",
          "fabrication_note": "<1 short sentence, explicitly hedged, on whether anything about
              the document's visual presentation looks unusual (e.g. inconsistent fonts,
              mismatched totals, missing standard invoice elements). You are a general-purpose
              vision model, not a forensic document examiner — never state a fabrication
              probability or claim certainty, only note what you observe or say nothing looks
              unusual.>,
          "match_score": <integer 0-100, consistent with match_reasoning above and the graduated
              rubric — do not restate a different judgment than what match_reasoning already
              concluded>
        }

        If the image isn't a readable document at all (e.g. blank, unrelated photo), use
        match_score 0 and explain that in match_reasoning.
        """;

    private readonly HttpClient _httpClient;
    private readonly OpenAiConfig _config;
    private readonly ILogger<OpenAiDocumentVerificationService> _logger;

    public OpenAiDocumentVerificationService(HttpClient httpClient, IOptions<OpenAiConfig> config, ILogger<OpenAiDocumentVerificationService> logger)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
        _httpClient.BaseAddress = new Uri("https://api.openai.com/v1/");
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _config.ApiKey);
    }

    public async Task<DocumentVerificationResult> VerifyAsync(byte[] fileBytes, string contentType, IReadOnlyList<DocumentVerificationRow> rows)
    {
        var base64 = Convert.ToBase64String(fileBytes);

        // PDFs go through OpenAI's own "file" input (it extracts text + renders pages as images
        // server-side) rather than us converting PDF pages to images ourselves — that would mean
        // adding a PDF-rendering dependency to this .NET backend for no real benefit. Anything
        // else reaching this point is a plain image, sent as a normal image_url data URL.
        object documentPart = string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
            ? new { type = "file", file = new { filename = "document.pdf", file_data = $"data:application/pdf;base64,{base64}" } }
            : new { type = "image_url", image_url = new { url = $"data:{contentType};base64,{base64}" } };

        var requestBody = new
        {
            model = string.IsNullOrWhiteSpace(_config.Model) ? "gpt-4o-mini" : _config.Model,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = SystemPrompt },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = JsonSerializer.Serialize(rows) },
                        documentPart
                    }
                }
            },
            temperature = 0.1
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("chat/completions", requestBody);
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>();
            var text = payload?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("OpenAI returned an empty completion.");
            }

            var parsed = JsonSerializer.Deserialize<VerificationJson>(text, JsonOptions)
                ?? throw new InvalidOperationException("Could not parse the verification JSON.");

            return new DocumentVerificationResult(
                Math.Clamp(parsed.MatchScore, 0, 100),
                parsed.MatchReasoning ?? "",
                parsed.FabricationNote ?? "",
                parsed.ExtractedBeneficiaryName,
                parsed.ExtractedAmount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Document verification failed");
            return new DocumentVerificationResult(null, $"Verification unavailable: {ex.Message}", "", null, null);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private class VerificationJson
    {
        [JsonPropertyName("match_score")]
        public int MatchScore { get; set; }

        [JsonPropertyName("match_reasoning")]
        public string? MatchReasoning { get; set; }

        [JsonPropertyName("fabrication_note")]
        public string? FabricationNote { get; set; }

        [JsonPropertyName("extracted_beneficiary_name")]
        public string? ExtractedBeneficiaryName { get; set; }

        [JsonPropertyName("extracted_amount")]
        public string? ExtractedAmount { get; set; }
    }

    private class ChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }
    }

    private class Choice
    {
        [JsonPropertyName("message")]
        public ChatMessage? Message { get; set; }
    }

    private class ChatMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}
