using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GenericBank.Api.Configuration;
using Microsoft.Extensions.Options;

namespace GenericBank.Api.Services.Llm;

public class OpenAiSwiftMessageGenerator : ISwiftMessageGenerator
{
    // Deliberately not a real SWIFT MT103 — this mirrors the exact simplified pipe-delimited
    // tag format the reference bank's internal ops emails already used, so the shape here must
    // match theirs, not the real MT103 spec.
    private const string SystemPrompt = """
        You generate a mock, internal "SWIFT-style" payment confirmation line for a bank's
        payment-operations staff email. This is NOT a real SWIFT MT103 message — it is a
        simplified, pipe-delimited internal format. Always output it in exactly this tag order,
        as ONE single line with no line breaks:

        :201:<remittance reference>|:23b1:CRED|:32a1:<value date DD-MM-YYYY>|:32a2:<currency>|:32a3: <amount>|:33b1:<currency>|:33b2: <amount>|:50k1:/<remitter account number>|:50k2:<remitter name>|:50k3:<remitter address line>|:50k4:<remitter address line>|:50k5:<remitter city/country>|:57a2:<beneficiary bank BIC>|:591:/<beneficiary account or IBAN>|:592:<beneficiary name>|:593:<beneficiary secondary name or blank>|:594:|:595:<beneficiary address/country>|:701:BANK|:71a1:<charge option>|

        Rules:
        - Use the exact real values supplied to you (as JSON) for: remittance reference, value
          date, currency, amount, remitter account number, remitter name, beneficiary name,
          beneficiary account/IBAN, beneficiary BIC (if given), charge option.
        - For any field with no real value given (address lines, beneficiary secondary name,
          beneficiary bank BIC if missing), invent brief, plausible, clearly-fictional filler in
          the same terse style as the real fields — never leave a tag's value empty unless the
          template above shows it empty (:594: only).
        - Output ONLY that single pipe-delimited line. No explanation, no markdown, no code
          fences, no surrounding quotes.
        """;

    private readonly HttpClient _httpClient;
    private readonly OpenAiConfig _config;
    private readonly ILogger<OpenAiSwiftMessageGenerator> _logger;

    public OpenAiSwiftMessageGenerator(HttpClient httpClient, IOptions<OpenAiConfig> config, ILogger<OpenAiSwiftMessageGenerator> logger)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
        _httpClient.BaseAddress = new Uri("https://api.openai.com/v1/");
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _config.ApiKey);
    }

    public async Task<string> GenerateAsync(SwiftMessageContext context)
    {
        var requestBody = new
        {
            model = string.IsNullOrWhiteSpace(_config.Model) ? "gpt-4o-mini" : _config.Model,
            messages = new object[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = JsonSerializer.Serialize(context) }
            },
            temperature = 0.6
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

            return text;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SWIFT message generation failed for reference {Reference}", context.RemittanceReference);
            return $"[SWIFT message unavailable — generation failed: {ex.Message}]";
        }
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
