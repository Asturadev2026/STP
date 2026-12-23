namespace GenericBank.Api.Configuration;

public class BankConfig
{
    public string DisplayName { get; set; } = "BankOne";
    public string HomeCurrency { get; set; } = "USD";
    public string ReferenceCurrency { get; set; } = "USD";
}

public class JwtConfig
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ZBankAPI";
    public string Audience { get; set; } = "ZBankFrontend";
    public int ExpiryMinutes { get; set; } = 60;
}

public class SmtpConfig
{
    public string Provider { get; set; } = "Console"; // "Console" | "Smtp"
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "BankOne";
    public bool UseSsl { get; set; } = true;
}

public class CorsConfig
{
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
}

public class OpenAiConfig
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o-mini";
}
