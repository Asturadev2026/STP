using Microsoft.Extensions.Caching.Memory;

namespace GenericBank.Api.Services.Security;

/// <summary>
/// Self-hosted math captcha: no external service, no API keys, identical behavior in local
/// dev and production. Challenges live in-memory (5 min TTL, single-use) — captcha state
/// doesn't need to survive a restart or be shared across instances for this app's scale.
/// </summary>
public class CaptchaService : ICaptchaService
{
    private static readonly TimeSpan ChallengeTtl = TimeSpan.FromMinutes(5);
    private readonly IMemoryCache _cache;

    public CaptchaService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public CaptchaChallenge GenerateChallenge()
    {
        var a = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, 10);
        var b = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, 10);
        var useAddition = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 2) == 0;

        var answer = useAddition ? a + b : Math.Max(a, b) - Math.Min(a, b);
        var question = useAddition ? $"What is {a} + {b}?" : $"What is {Math.Max(a, b)} - {Math.Min(a, b)}?";

        var captchaId = Guid.NewGuid();
        _cache.Set(CacheKey(captchaId), answer.ToString(), ChallengeTtl);

        return new CaptchaChallenge(captchaId, question);
    }

    public bool Validate(Guid captchaId, string answer)
    {
        var key = CacheKey(captchaId);
        if (!_cache.TryGetValue(key, out string? expected))
        {
            return false;
        }

        _cache.Remove(key); // single-use, regardless of outcome

        return string.Equals(expected?.Trim(), answer?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string CacheKey(Guid captchaId) => $"captcha:{captchaId}";
}
