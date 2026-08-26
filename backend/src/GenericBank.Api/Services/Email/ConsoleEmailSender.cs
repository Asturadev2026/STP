namespace GenericBank.Api.Services.Email;

public class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;

    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        _logger.LogInformation(
            "\n===== EMAIL (console dev sender) =====\nTo: {To}\nSubject: {Subject}\n{Body}\n========================================",
            toEmail, subject, htmlBody);
        return Task.CompletedTask;
    }
}
