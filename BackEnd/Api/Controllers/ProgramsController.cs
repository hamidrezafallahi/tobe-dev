using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Catalog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class ProgramsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => (await mediator.Send(new GetProgramsQuery(), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetProgramByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProgramRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateProgramCommand(
            request.Name, request.Code, request.Description, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateProgramRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateProgramCommand(
            id, request.Name, request.Code, request.Description, request.IsActive, User.GetUserId()), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteProgramCommand(id, User.GetUserId()), ct))
            .ToActionResult();
}

public record CreateProgramRequest(string Name, string Code, string? Description);
public record UpdateProgramRequest(string Name, string Code, string? Description, bool IsActive);
