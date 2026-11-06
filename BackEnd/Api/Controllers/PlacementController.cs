using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Placement;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PlacementController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListPublished(CancellationToken ct)
        => (await mediator.Send(new GetPublishedPlacementTestsQuery(), ct)).ToActionResult();

    [HttpGet("suggestions")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Suggestions([FromQuery] int studentUserId, CancellationToken ct)
    {
        if (studentUserId <= 0)
            return ServiceResult<object>.Failed("studentUserId is required.").ToActionResult();
        return (await mediator.Send(new GetPlacementAdmissionQuery(studentUserId), ct)).ToActionResult();
    }

    [HttpGet("attempts/recent")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> RecentAttempts([FromQuery] int take = 10, CancellationToken ct = default)
        => (await mediator.Send(new GetRecentPlacementAttemptsQuery(take), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetPlacementTestQuery(id), ct)).ToActionResult();

    [HttpGet("attempts/mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyPlacementAttemptsQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/attempts")]
    public async Task<IActionResult> Submit(int id, [FromBody] SubmitPlacementAttemptRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SubmitPlacementAttemptCommand(
            id,
            userId.Value,
            request.Answers ?? []), ct)).ToActionResult();
    }
}

public record SubmitPlacementAttemptRequest(List<SubmitPlacementAnswerDto>? Answers);
