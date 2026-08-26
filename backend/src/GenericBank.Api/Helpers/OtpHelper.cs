namespace GenericBank.Api.Helpers;

public static class OtpHelper
{
    public static string GenerateCode()
    {
        var value = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 10000);
        return value.ToString("D4");
    }
}
