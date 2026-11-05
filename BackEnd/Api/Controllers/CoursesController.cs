using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Catalog;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class CoursesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? programId, CancellationToken ct)
        => (await mediator.Send(new GetCoursesQuery(programId), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetCourseByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCourseRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateCourseCommand(
            request.ProgramId,
            request.Name,
            request.LevelCode,
            request.DefaultCapacity,
            request.DefaultSessionCount,
            request.DefaultDurationMinutes,
            request.SyllabusSummary,
            User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCourseRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateCourseCommand(
            id,
            request.Name,
            request.LevelCode,
            request.DefaultCapacity,
            request.DefaultSessionCount,
            request.DefaultDurationMinutes,
            request.SyllabusSummary,
            request.IsActive,
            User.GetUserId()), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteCourseCommand(id, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPost("{id:int}/classes")]
    public async Task<IActionResult> CreateClass(int id, [FromBody] CreateClassFromCourseRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateClassFromCourseCommand(
            id,
            request.TermId,
            request.TeacherUserId,
            request.Title,
            request.Capacity,
            User.GetUserId(),
            request.DeliveryMode,
            request.Format), ct))
            .ToActionResult();
}

public record CreateCourseRequest(
    int ProgramId,
    string Name,
    string LevelCode,
    int DefaultCapacity = 10,
    int? DefaultSessionCount = null,
    int DefaultDurationMinutes = 90,
    string? SyllabusSummary = null);

public record UpdateCourseRequest(
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    bool IsActive);

public record CreateClassFromCourseRequest(int TermId, int? TeacherUserId, string? Title, int? Capacity, string? DeliveryMode = null, string? Format = null);
