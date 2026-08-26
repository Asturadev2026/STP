using System.Security.Claims;
using GenericBank.Api.Repositories.Interfaces;

namespace GenericBank.Api.Middleware;

/// <summary>
/// Enforces the "must change temporary password before doing anything else" rule at the API
/// level, not just as a frontend redirect — a user with first_login=true (set on
/// registration and re-armed on any admin-triggered password reset) can only hit a small
/// allow-list of auth endpoints until they change their password.
/// </summary>
public class ForcePasswordChangeMiddleware
{
    private static readonly HashSet<string> AllowedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/auth/change-password",
        "/api/auth/me",
        "/api/auth/logout",
    };

    private readonly RequestDelegate _next;

    public ForcePasswordChangeMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IAuthRepository authRepository)
    {
        if (context.User.Identity?.IsAuthenticated == true && !AllowedPaths.Contains(context.Request.Path.Value ?? ""))
        {
            var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userIdClaim is not null && Guid.TryParse(userIdClaim, out var userId))
            {
                var user = await authRepository.GetByIdAsync(userId);
                if (user is { FirstLogin: true })
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(
                        "{\"success\":false,\"message\":\"You must change your temporary password before continuing.\"}");
                    return;
                }
            }
        }

        await _next(context);
    }
}

public static class ForcePasswordChangeMiddlewareExtensions
{
    public static IApplicationBuilder UseForcePasswordChange(this IApplicationBuilder app)
        => app.UseMiddleware<ForcePasswordChangeMiddleware>();
}
