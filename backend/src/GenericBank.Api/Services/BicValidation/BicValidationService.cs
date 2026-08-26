using System.Text.RegularExpressions;
using Dapper;
using GenericBank.Api.Configuration;

namespace GenericBank.Api.Services.BicValidation;

/// <summary>
/// SWIFT BIC format is 8 or 11 characters: 4-letter bank code, 2-letter country code,
/// 2 alphanumeric location code, optional 3 alphanumeric branch code.
/// </summary>
public partial class BicValidationService : IBicValidationService
{
    [GeneratedRegex("^[A-Z]{4}[A-Z]{2}[A-Z0-9]{2}([A-Z0-9]{3})?$")]
    private static partial Regex BicPattern();

    private readonly IDbConnectionFactory _factory;

    public BicValidationService(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public bool IsValidFormat(string bic) => !string.IsNullOrWhiteSpace(bic) && BicPattern().IsMatch(bic.ToUpperInvariant());

    public async Task<bool> ExistsInDirectoryAsync(string bic)
    {
        using var conn = _factory.CreateConnection();
        var count = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM bic_directory WHERE bic = @Bic AND is_active = true",
            new { Bic = bic.ToUpperInvariant() });
        return count > 0;
    }
}
