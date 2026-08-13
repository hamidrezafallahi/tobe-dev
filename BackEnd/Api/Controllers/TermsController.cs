using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Terms;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class TermsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => (await mediator.Send(new GetAcademicTermsQuery(), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetAcademicTermByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTermRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateAcademicTermCommand(
            request.Name, request.Code, request.StartDate, request.EndDate, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTermRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateAcademicTermCommand(
            id, request.Name, request.Code, request.StartDate, request.EndDate, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPost("{id:int}/close")]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
        => (await mediator.Send(new SetAcademicTermStatusCommand(id, false, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPost("{id:int}/open")]
    public async Task<IActionResult> Open(int id, CancellationToken ct)
        => (await mediator.Send(new SetAcademicTermStatusCommand(id, true, User.GetUserId()), ct))
            .ToActionResult();
}

public record CreateTermRequest(string Name, string Code, DateOnly StartDate, DateOnly EndDate);
public record UpdateTermRequest(string Name, string Code, DateOnly StartDate, DateOnly EndDate);
