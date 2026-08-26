using System.Security.Claims;
using GenericBank.Api.DTOs.Auth;
using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services.Interfaces;
using GenericBank.Api.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ICaptchaService _captchaService;
    private readonly IAuthRepository _authRepository;

    public AuthController(IAuthService authService, ICaptchaService captchaService, IAuthRepository authRepository)
    {
        _authService = authService;
        _captchaService = captchaService;
        _authRepository = authRepository;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult GetCaptcha()
    {
        var challenge = _captchaService.GenerateChallenge();
        return Ok(new { captcha_id = challenge.CaptchaId, question = challenge.Question });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth_sensitive")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!_captchaService.Validate(request.CaptchaId, request.CaptchaAnswer))
        {
            return BadRequest(new LoginResponse(false, "Incorrect captcha answer. Please try again.", null));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (success, message, userId) = await _authService.LoginAsync(request.Username, request.Password, ip);
        return Ok(new LoginResponse(success, message, userId));
    }

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth_sensitive")]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        var (success, message, token, user) = await _authService.VerifyOtpAsync(request.UserId, request.Code);
        if (!success || token is null || user is null)
        {
            // 400, not 401: this is a pre-auth flow (AllowAnonymous, no session exists yet) —
            // a wrong/expired code is a validation failure, not "your session expired." Using
            // 401 here collided with apiClient's global 401-interceptor (which hard-redirects
            // to /login on any 401), so a wrong OTP bounced the user off the OTP page instead
            // of showing the error in place.
            return BadRequest(new ApiResult(false, message));
        }

        Response.Cookies.Append("auth_token", token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Expires = DateTimeOffset.UtcNow.AddHours(1)
        });

        return Ok(new
        {
            success = true,
            message,
            user = new MeResponse(user.Id, user.Username, user.FullName, user.Email, user.Role, user.FirstLogin, user.CustomerSegment)
        });
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth_sensitive")]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request)
    {
        var (success, message) = await _authService.ResendOtpAsync(request.UserId);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("register")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin},{UserRoles.Rm}")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var creatorRole = User.FindFirstValue(ClaimTypes.Role)!;
        var (success, message, _) = await _authService.RegisterAsync(request, CurrentUserId, creatorRole);
        return success ? Ok(new RegisterResponse(success, message)) : BadRequest(new RegisterResponse(success, message));
    }

    [HttpPost("register-customer")]
    [Authorize(Roles = UserRoles.Rm)]
    public async Task<IActionResult> RegisterCustomer([FromBody] RegisterCustomerRequest request)
    {
        var (success, message, _) = await _authService.RegisterCustomerAsync(request, CurrentUserId);
        return success ? Ok(new RegisterResponse(success, message)) : BadRequest(new RegisterResponse(success, message));
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var (success, message) = await _authService.ChangePasswordAsync(CurrentUserId, request.CurrentPassword, request.NewPassword);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth_sensitive")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var (success, message) = await _authService.ForgotPasswordAsync(request.Email);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("unlock-account/{userId:guid}")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> UnlockAccount(Guid userId)
    {
        var actorRole = User.FindFirstValue(ClaimTypes.Role)!;
        var (success, message) = await _authService.UnlockAccountAsync(userId, CurrentUserId, actorRole);
        return Ok(new ApiResult(success, message));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _authRepository.InsertAuditLogAsync(CurrentUserId, AuditActions.Logout, "SUCCESS", null, null);
        Response.Cookies.Delete("auth_token");
        return Ok(new ApiResult(true, "Logged out."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await _authService.GetUserAsync(CurrentUserId);
        if (user is null)
        {
            return NotFound();
        }
        return Ok(new MeResponse(user.Id, user.Username, user.FullName, user.Email, user.Role, user.FirstLogin, user.CustomerSegment));
    }
}
