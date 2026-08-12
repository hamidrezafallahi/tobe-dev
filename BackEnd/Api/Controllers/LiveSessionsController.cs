using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LiveSessionsController(IMediator mediator) : ControllerBase
{
    [HttpGet("active")]
    public async Task<IActionResult> ListActive(CancellationToken ct)
        => Ok(await mediator.Send(new ListActiveLiveSessionsQuery(), ct));

    [HttpPost("open")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Open([FromBody] OpenSessionRequest request, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return Ok(await mediator.Send(new OpenLiveSessionCommand(request.ClassId, teacherId.Value), ct));
    }

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return Ok(await mediator.Send(new CloseLiveSessionCommand(id, teacherId.Value), ct));
    }

    [HttpPost("{id:int}/join")]
    public async Task<IActionResult> Join(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return Ok(await mediator.Send(new JoinLiveSessionCommand(id, userId.Value), ct));
    }

    [HttpPost("{id:int}/leave")]
    public async Task<IActionResult> Leave(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return Ok(await mediator.Send(new LeaveLiveSessionCommand(id, userId.Value), ct));
    }

    [HttpPost("{id:int}/participants/{userId:int}/media")]
    [Authorize(Roles = RoleNames.Teacher)]
    public async Task<IActionResult> SetMedia(int id, int userId, [FromBody] MediaPermissionRequest request, CancellationToken ct)
    {
        var teacherId = User.GetUserId();
        if (teacherId is null) return Unauthorized();
        return Ok(await mediator.Send(new SetParticipantMediaCommand(
            id, teacherId.Value, userId, request.HasAudio, request.HasVideo), ct));
    }
}

public record OpenSessionRequest(int ClassId);
public record MediaPermissionRequest(bool HasAudio, bool HasVideo);
