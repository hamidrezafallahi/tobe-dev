using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LiveSessionsController(IMediator mediator, IConfiguration configuration) : ControllerBase
{
    [HttpGet("active")]
    public async Task<IActionResult> ListActive(CancellationToken ct)
        => (await mediator.Send(new ListActiveLiveSessionsQuery(), ct)).ToActionResult();

    [HttpGet("ice-servers")]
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

    [HttpPost("open")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Open([FromBody] OpenSessionRequest request, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return (await mediator.Send(new OpenLiveSessionCommand(request.ClassId, teacherId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return (await mediator.Send(new CloseLiveSessionCommand(id, teacherId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/join")]
    public async Task<IActionResult> Join(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new JoinLiveSessionCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/leave")]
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
}

public record OpenSessionRequest(int ClassId);
public record MediaPermissionRequest(bool HasAudio, bool HasVideo);
