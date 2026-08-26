namespace GenericBank.Api.Services.Llm;

/// <summary>The real payment facts known for a completed remittance — everything the LLM is
/// told to use verbatim rather than invent.</summary>
public record SwiftMessageContext(
    string RemittanceReference,
    DateOnly ValueDate,
    string Currency,
    decimal Amount,
    string RemitterAccountId,
    string RemitterName,
    string BeneficiaryName,
    string? BeneficiaryAccountOrIban,
    string? BeneficiaryBic,
    string? BeneficiaryCountry,
    string ChargeOption,
    string? PurposeCode);

/// <summary>
/// Generates the free-text "SWIFT Message" block included in the STP payment-result email, by
/// asking an LLM to produce it rather than assembling it from a fixed C# string template — this
/// app has no real correspondent-bank/address data to fill every field a real message would
/// carry, so the model is given the real facts it does have and asked to plausibly fill the rest
/// in the same terse style, the same way the other pluggable providers (AML, FX, core banking)
/// simulate a real external system.
/// </summary>
public interface ISwiftMessageGenerator
{
    Task<string> GenerateAsync(SwiftMessageContext context);
}
