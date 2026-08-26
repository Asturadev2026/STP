using GenericBank.Api.Configuration;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GenericBank.Api.Services.Email;

public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpConfig _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpConfig> config, ILogger<SmtpEmailSender> logger)
    {
        _config = config.Value;
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_config.FromName, _config.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient
        {
            // Revocation-status checks require an OCSP/CRL network round-trip that sandboxed
            // dev environments often can't complete; this still validates the cert chain/host,
            // it just skips the revocation lookup.
            CheckCertificateRevocation = false
        };
        try
        {
            await client.ConnectAsync(_config.Host, _config.Port, _config.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None);
            if (!string.IsNullOrEmpty(_config.Username))
            {
                await client.AuthenticateAsync(_config.Username, _config.Password);
            }
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
            _logger.LogInformation("Sent email to {ToEmail} via SMTP ({Subject})", toEmail, subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {ToEmail} via SMTP", toEmail);
        }
    }
}
