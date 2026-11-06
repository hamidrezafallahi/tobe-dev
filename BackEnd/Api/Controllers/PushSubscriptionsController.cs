using LanguageInstitute.Application.Features.Notifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PushSubscriptionsController(IMediator mediator) : ControllerBase
{
    [HttpGet("config")]
    public async Task<IActionResult> Config(CancellationToken ct) =>
        (await mediator.Send(new GetPushConfigQuery(), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Save([FromBody] SavePushSubscriptionRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SavePushSubscriptionCommand(
            userId.Value,
            request.Endpoint ?? "",
            request.P256dh ?? "",
            request.Auth ?? ""), ct)).ToActionResult();
    }

    [HttpPost("remove")]
    public async Task<IActionResult> Remove([FromBody] RemovePushSubscriptionRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new RemovePushSubscriptionCommand(userId.Value, request.Endpoint ?? ""), ct)).ToActionResult();
    }
}

public record SavePushSubscriptionRequest(string? Endpoint, string? P256dh, string? Auth);

public record RemovePushSubscriptionRequest(string? Endpoint);
