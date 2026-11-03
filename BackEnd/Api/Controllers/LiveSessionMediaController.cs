using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Classroom media transport: which provider the client should use, and LiveKit join tokens.
/// Kept apart from LiveSessionsController so the media layer can change without touching class workflows.
/// </summary>
[ApiController]
[Route("api/LiveSessions")]
[Authorize]
public class LiveSessionMediaController(IMediator mediator) : ControllerBase
{
    /// <summary>"legacy" (browser mesh) or "livekit" (SFU), from Media__Provider.</summary>
    [HttpGet("media-provider")]
    [GuestAccess]
    public async Task<IActionResult> MediaProvider(CancellationToken ct)
        => (await mediator.Send(new GetMediaProviderQuery(), ct)).ToActionResult();

    /// <summary>
    /// LiveKit token for the caller in this session. The caller must already be an admitted participant;
    /// room, identity and rights come from the server, never from the request.
    /// </summary>
    [HttpPost("{id:int}/livekit-token")]
    [GuestAccess]
    public async Task<IActionResult> LiveKitToken(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new IssueLiveKitTokenQuery(id, userId.Value), ct);
        Response.Headers.CacheControl = "no-store";
        return result.ToActionResult();
    }
}
