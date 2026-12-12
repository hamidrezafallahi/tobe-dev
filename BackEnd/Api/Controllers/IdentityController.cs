using Api;
using LanguageInstitute.Application.Features.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IdentityController(IMediator mediator, IConfiguration configuration) : ControllerBase
{
    // A checksum cannot prove control of a national code, email or phone. Require an explicit
    // operational opt-in until an ownership-verification or reception approval flow is approved.
    private bool PublicRegistrationEnabled => configuration.GetValue("Identity:AllowUnverifiedPublicRegistration", false);

    [HttpGet("registration-status")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult RegistrationStatus() => Ok(new { enabled = PublicRegistrationEnabled });

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Register([FromBody] RegisterStudentRequest request, CancellationToken ct)
    {
        if (!PublicRegistrationEnabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { isSuccess = false, error = "Registration is temporarily unavailable." });
        return (await mediator.Send(new RegisterStudentCommand(
            request.Email, request.Password, request.FullName, request.Phone, request.IsForeignNational, request.Username), ct)).ToActionResult();
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
        => (await mediator.Send(new LoginCommand(request.Identifier is not null && request.Email is not null ? string.Empty : request.Identifier ?? request.Email ?? string.Empty, request.Password), ct)).ToActionResult();

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
        => (await mediator.Send(new RefreshTokenCommand(request.RefreshToken), ct)).ToActionResult();

    [HttpPost("logout-refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> LogoutRefresh([FromBody] LogoutRefreshRequest request,CancellationToken ct)
        => (await mediator.Send(new LogoutRefreshCommand(request.RefreshToken),ct)).ToActionResult();

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if(User.GetUserId() is not int id || !int.TryParse(User.FindFirst("tobe_session_id")?.Value,out int sessionId))
            return Unauthorized();
        return (await mediator.Send(new LogoutCommand(id,sessionId),ct)).ToActionResult();
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ChangePasswordCommand(
            userId.Value, request.CurrentPassword, request.NewPassword), ct)).ToActionResult();
    }

    [HttpGet("me")]
    [Authorize]
    [GuestAccess]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMeQuery(userId.Value), ct)).ToActionResult();
    }
}

public record RegisterStudentRequest(string? Email, string Password, string FullName, string? Phone,
    bool? IsForeignNational = null, string? Username = null);
public record LoginRequest(string? Email, string Password, string? Identifier = null);
public record RefreshRequest(string RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed class LogoutRefreshRequest
{
    public string RefreshToken { get; init; }="";
}
