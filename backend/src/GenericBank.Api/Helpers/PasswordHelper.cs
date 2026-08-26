namespace GenericBank.Api.Helpers;

public static class PasswordHelper
{
    public static string Hash(string plainText) => BCrypt.Net.BCrypt.HashPassword(plainText);

    public static bool Verify(string plainText, string hash) => BCrypt.Net.BCrypt.Verify(plainText, hash);

    public static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789!@#$%";
        var bytes = new byte[12];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        var result = new char[12];
        for (var i = 0; i < bytes.Length; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }
}
