using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class UsersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? role, CancellationToken ct)
        => (await mediator.Send(new GetUsersQuery(role), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetUserByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateUserCommand(
            request.Email, request.Password, request.FullName, request.Role, request.Phone, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateUserCommand(
            id, request.FullName, request.Phone, request.Role, request.IsActive, request.NewPassword, User.GetUserId()), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteUserCommand(id, User.GetUserId()), ct)).ToActionResult();
}

public record CreateUserRequest(string Email, string Password, string FullName, string Role, string? Phone);
public record UpdateUserRequest(string FullName, string? Phone, string? Role, bool IsActive, string? NewPassword);
