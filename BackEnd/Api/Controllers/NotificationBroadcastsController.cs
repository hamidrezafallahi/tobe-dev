using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Notifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Director and staff send a notification to everyone, to one role, or to the students of a class, course or program.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff}")]
public class NotificationBroadcastsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        (await mediator.Send(new GetNotificationBroadcastsQuery(), ct)).ToActionResult();

    [HttpGet("audience-count")]
    public async Task<IActionResult> AudienceCount([FromQuery] string? audience, [FromQuery] int? targetId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetBroadcastAudienceCountQuery(audience, targetId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    public async Task<IActionResult> Send([FromBody] SendBroadcastRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SendNotificationBroadcastCommand(
            request.Audience,
            request.TargetId,
            request.Title,
            request.Body ?? "",
            userId.Value), ct)).ToActionResult();
    }
}

public record SendBroadcastRequest(string? Audience, int? TargetId, string? Title, string? Body);
