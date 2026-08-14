using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Waitlist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WaitlistController(IMediator mediator) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyWaitlistQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/accept")]
    public async Task<IActionResult> Accept(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new AcceptWaitlistOfferCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var isStaff = User.IsInRole(RoleNames.Director)
            || User.IsInRole(RoleNames.Staff)
            || User.IsInRole(RoleNames.Developer);
        return (await mediator.Send(new CancelWaitlistEntryCommand(id, userId, isStaff), ct)).ToActionResult();
    }
}
