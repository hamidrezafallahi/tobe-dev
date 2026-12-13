using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Occurrences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OccurrencesController(IMediator mediator) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyOccurrencesQuery(userId.Value, fromUtc, toUtc), ct))
            .ToActionResult();
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int classId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken ct)
    {
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();
        return (await mediator.Send(new GetClassOccurrencesQuery(classId, fromUtc, toUtc), ct))
            .ToActionResult();
    }

    [HttpGet("planning-summary")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> PlanningSummary([FromQuery] int classId, CancellationToken ct)
    {
        var actor = User.GetUserId();
        if (actor is null) return Unauthorized();
        if (classId <= 0) return ServiceResult<object>.Failed("classId is required.").ToActionResult();
        return (await mediator.Send(new GetClassPlanningSummaryQuery(classId, actor.Value), ct)).ToActionResult();
    }

    [HttpPost("generate")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Generate([FromBody] GenerateOccurrencesRequest request, CancellationToken ct)
        => (await mediator.Send(new GenerateClassOccurrencesCommand(
            request.ClassId, request.WeeksAhead <= 0 ? 4 : request.WeeksAhead, User.GetUserId(), request.FromDateUtc), ct))
            .ToActionResult();

    [HttpPost("generate-mine")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> GenerateMine(
        [FromBody] GenerateMineOccurrencesRequest? request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var weeks = request is { WeeksAhead: > 0 and <= 12 } ? request.WeeksAhead : 4;
        return (await mediator.Send(new GenerateMyOccurrencesCommand(userId.Value, weeks, userId, request?.FromDateUtc), ct))
            .ToActionResult();
    }
}

public record GenerateOccurrencesRequest(int ClassId, int WeeksAhead = 4, DateOnly? FromDateUtc = null);

public record GenerateMineOccurrencesRequest(int WeeksAhead = 4, DateOnly? FromDateUtc = null);
