namespace GenericBank.Api.Services.Security;

public record CaptchaChallenge(Guid CaptchaId, string Question);

public interface ICaptchaService
{
    CaptchaChallenge GenerateChallenge();
    bool Validate(Guid captchaId, string answer);
}
