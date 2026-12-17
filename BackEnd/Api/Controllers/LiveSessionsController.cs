using Api.Hubs;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.SessionQuality;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LiveSessionsController(
    IMediator mediator,
    IConfiguration configuration,
    ISessionQualityStore qualityStore,
    IHubContext<ClassroomHub> hub) : ControllerBase
{
    [HttpGet("active")]
    public async Task<IActionResult> ListActive(CancellationToken ct)
        => (await mediator.Send(new ListActiveLiveSessionsQuery(), ct)).ToActionResult();

    [HttpGet("ice-servers")]
    [GuestAccess]
    public IActionResult IceServers()
    {
        var servers = new List<IceServerDto>();
        var stunUrls = configuration.GetSection("WebRtc:StunUrls").Get<string[]>()
            ?? ["stun:stun.l.google.com:19302", "stun:stun1.l.google.com:19302"];
        foreach (var url in stunUrls.Where(u => !string.IsNullOrWhiteSpace(u)))
            servers.Add(new IceServerDto(url, null, null));

        var turnUrl = configuration["WebRtc:Turn:Urls"];
        if (!string.IsNullOrWhiteSpace(turnUrl))
        {
            servers.Add(new IceServerDto(
                turnUrl,
                configuration["WebRtc:Turn:Username"],
                configuration["WebRtc:Turn:Credential"]));
        }

        return Ok(ServiceResult<IceServersDto>.Ok(new IceServersDto(servers)));
    }

    /// <summary>P078/P097 — Developer tools: recent packet-loss proxy samples.</summary>
    [HttpGet("quality-samples")]
    [Authorize(Roles = RoleNames.Developer)]
    public IActionResult QualitySamples([FromQuery] int? sessionId, [FromQuery] int take = 100)
    {
        var samples = qualityStore.Recent(take, sessionId);
        return Ok(ServiceResult<SessionQualitySamplesDto>.Ok(new SessionQualitySamplesDto(samples)));
    }

    [HttpPost("open")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Open([FromBody] OpenSessionRequest request, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return (await mediator.Send(new OpenLiveSessionCommand(
            request.ClassId, teacherId.Value, request.OccurrenceId), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        var result = await mediator.Send(new CloseLiveSessionCommand(id, teacherId.Value), ct);
        // Everyone still in the room moves to the after-class summary.
        if (result.IsSuccess && result.Data is { RoomCode.Length: > 0 } closed)
            await ClassroomHub.BroadcastSessionEndedAsync(hub, closed.RoomCode, closed.Id);
        return result.ToActionResult();
    }

    [HttpPost("{id:int}/join")]
    [GuestAccess]
    public async Task<IActionResult> Join(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new JoinLiveSessionCommand(id, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Public class link: current state (teacher/director).</summary>
    [HttpGet("{id:int}/public-link")]
    public async Task<IActionResult> GetPublicLink(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetPublicLinkQuery(id, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Public class link: create it, or return the one already shared.</summary>
    [HttpPost("{id:int}/public-link")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> EnablePublicLink(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new EnablePublicLinkCommand(id, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Public class link: turn it off so shared copies stop working.</summary>
    [HttpDelete("{id:int}/public-link")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> DisablePublicLink(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DisablePublicLinkCommand(id, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Anyone signed in who opened /join/{token} gets a pass to that session.</summary>
    [HttpPost("public/{token}/join")]
    [GuestAccess]
    public async Task<IActionResult> JoinByPublicLink(string token, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new JoinByPublicLinkCommand(token, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Public link without an account: a name is enough; the guest account can reach only the classroom.</summary>
    [HttpPost("public/{token}/guest")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> JoinAsGuest(string token, [FromBody] GuestJoinRequest request, CancellationToken ct)
        => (await mediator.Send(new JoinAsGuestCommand(token, request.FirstName, request.LastName,
            request.Phone, request.IsForeignNational, request.PhoneCountryCode), ct)).ToActionResult();

    [HttpPost("{id:int}/leave")]
    [GuestAccess]
    public async Task<IActionResult> Leave(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new LeaveLiveSessionCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/participants/{userId:int}/media")]
    [Authorize(Roles = RoleNames.Teacher)]
    public async Task<IActionResult> SetMedia(int id, int userId, [FromBody] MediaPermissionRequest request, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return (await mediator.Send(new SetParticipantMediaCommand(
            id, teacherId.Value, userId, request.HasAudio, request.HasVideo), ct)).ToActionResult();
    }

    /// <summary>P081 — start recording metadata (Pending).</summary>
    [HttpPost("{id:int}/recording/start")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> StartRecording(int id, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return (await mediator.Send(new StartSessionRecordingCommand(id, teacherId.Value), ct)).ToActionResult();
    }

    /// <summary>P081 — stop recording metadata → Available or Failed.</summary>
    [HttpPost("{id:int}/recording/stop")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> StopRecording(
        int id,
        [FromBody] StopRecordingRequest? request,
        CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        request ??= new StopRecordingRequest(false, null, null);
        return (await mediator.Send(new StopSessionRecordingCommand(
            id, teacherId.Value, request.Failed, request.Path, request.FailureReason), ct)).ToActionResult();
    }
}

public record OpenSessionRequest(int ClassId, int OccurrenceId);
public record GuestJoinRequest(string FirstName, string LastName, string Phone,
    bool IsForeignNational, string? PhoneCountryCode = null);
public record MediaPermissionRequest(bool HasAudio, bool HasVideo);
public record StopRecordingRequest(bool Failed, string? Path, string? FailureReason);
