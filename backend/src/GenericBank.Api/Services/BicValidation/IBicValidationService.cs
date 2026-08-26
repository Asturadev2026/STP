namespace GenericBank.Api.Services.BicValidation;

public interface IBicValidationService
{
    bool IsValidFormat(string bic);
    Task<bool> ExistsInDirectoryAsync(string bic);
}
