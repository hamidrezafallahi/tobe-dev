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
            return BadRequest(new { isSuccess = false, error = "classId is required." });
        return (await mediator.Send(new GetClassOccurrencesQuery(classId, fromUtc, toUtc), ct))
            .ToActionResult();
    }

    [HttpPost("generate")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Generate([FromBody] GenerateOccurrencesRequest request, CancellationToken ct)
        => (await mediator.Send(new GenerateClassOccurrencesCommand(
            request.ClassId, request.WeeksAhead <= 0 ? 4 : request.WeeksAhead, User.GetUserId()), ct))
            .ToActionResult();
}

public record GenerateOccurrencesRequest(int ClassId, int WeeksAhead = 4);
