using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClassesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await mediator.Send(new GetClassesQuery(), ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => Ok(await mediator.Send(new GetClassByIdQuery(id), ct));

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Create([FromBody] CreateClassRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new CreateClassCommand(
            request.Title, request.Level, request.TeacherUserId, request.Capacity, User.GetUserId()), ct));

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateClassRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new UpdateClassCommand(
            id, request.Title, request.Level, request.TeacherUserId, request.Capacity, request.IsActive, User.GetUserId()), ct));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => Ok(await mediator.Send(new DeleteClassCommand(id, User.GetUserId()), ct));

    [HttpPost("{id:int}/enroll")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Enroll(int id, [FromBody] EnrollRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new EnrollStudentCommand(id, request.StudentUserId, User.GetUserId()), ct));

    [HttpGet("{id:int}/schedules")]
    public async Task<IActionResult> Schedules(int id, CancellationToken ct)
        => Ok(await mediator.Send(new GetClassSchedulesQuery(id), ct));

    [HttpPost("{id:int}/materials")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> LinkMaterial(int id, [FromBody] LinkMaterialRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new LinkClassMaterialCommand(id, request.LibraryItemId, User.GetUserId()), ct));
}

public record CreateClassRequest(string Title, string Level, int? TeacherUserId, int Capacity = 10);
public record UpdateClassRequest(string Title, string Level, int? TeacherUserId, int Capacity, bool IsActive);
public record EnrollRequest(int StudentUserId);
public record LinkMaterialRequest(int LibraryItemId);
