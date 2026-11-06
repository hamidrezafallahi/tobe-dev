using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Gradebook;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
public class GradebookController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();
        return (await mediator.Send(new GetClassGradebookQuery(classId, userId.Value), ct)).ToActionResult();
    }

    /// <summary>P044 — Staff gradebook CSV download.</summary>
    [HttpGet("report.csv")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> ReportCsv([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();

        var result = await mediator.Send(new GetClassGradebookQuery(classId, userId.Value), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();

        var csv = GradebookCsvBuilder.ToCsv(result.Data);
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(csv))
            .ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"gradebook-class-{classId}.csv");
    }

    [HttpPut("weights")]
    public async Task<IActionResult> UpsertWeights(
        [FromBody] UpsertGradebookWeightsRequest body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpsertGradebookWeightsCommand(
            body.ClassId,
            body.CourseId,
            body.AttendancePercent,
            body.HomeworkPercent,
            body.QuizzesPercent,
            userId.Value), ct)).ToActionResult();
    }
}
