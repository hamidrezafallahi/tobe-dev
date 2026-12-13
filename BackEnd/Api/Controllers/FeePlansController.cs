using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class FeePlansController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? courseId,
        [FromQuery] int? classId,
        [FromQuery] int? termId,
        [FromQuery] int? programId,
        CancellationToken ct)
        => (await mediator.Send(new GetFeePlansQuery(courseId, classId, termId, programId), ct)).ToActionResult();

    [HttpGet("resolve")]
    public async Task<IActionResult> Resolve([FromQuery] int classId, CancellationToken ct)
    {
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();
        return (await mediator.Send(new ResolveClassFeePlanQuery(classId), ct)).ToActionResult();
    }

    [HttpPut]
    public async Task<IActionResult> Upsert([FromBody] UpsertFeePlanRequest body, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpsertFeePlanCommand(
            body.CourseId,
            body.ClassId,
            body.TermId,
            body.Title ?? "",
            body.Amount,
            body.Currency,
            userId.Value, body.ProgramId), ct)).ToActionResult();
    }
}
