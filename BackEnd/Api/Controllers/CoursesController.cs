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
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => (await mediator.Send(new GetCoursesQuery(), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetCourseByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCourseRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateCourseCommand(
            request.Name, request.Code, request.Description, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCourseRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateCourseCommand(
            id, request.Name, request.Code, request.Description, request.IsActive, User.GetUserId()), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteCourseCommand(id, User.GetUserId()), ct))
            .ToActionResult();
}

public record CreateCourseRequest(string Name, string Code, string? Description);

public record UpdateCourseRequest(string Name, string Code, string? Description, bool IsActive);
