using LanguageInstitute.Application.Features.Notifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyNotificationsQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetUnreadNotificationCountQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new MarkNotificationReadCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("read-related")]
    public async Task<IActionResult> MarkRelatedRead([FromBody] MarkRelatedReadRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new MarkRelatedNotificationsReadCommand(
            userId.Value, request.RelatedEntityType ?? "", request.RelatedEntityId), ct)).ToActionResult();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new MarkAllNotificationsReadCommand(userId.Value), ct)).ToActionResult();
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> Preferences(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyNotificationPreferencesQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreference([FromBody] SetNotificationPreferenceRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetMyNotificationPreferenceCommand(
            userId.Value, request.Category, request.PushEnabled), ct)).ToActionResult();
    }
}

public record MarkRelatedReadRequest(string? RelatedEntityType, int RelatedEntityId);

public record SetNotificationPreferenceRequest(string? Category, bool PushEnabled);
