using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Schedules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SchedulesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? classId, CancellationToken ct)
        => Ok(await mediator.Send(new GetSchedulesQuery(classId), ct));

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateScheduleRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new CreateScheduleCommand(
            request.ClassId, request.DayOfWeek, request.StartTime, request.EndTime,
            request.RoomOrOnlineNote, request.RecurringDescription, User.GetUserId()), ct));

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateScheduleRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new UpdateScheduleCommand(
            id, request.DayOfWeek, request.StartTime, request.EndTime,
            request.RoomOrOnlineNote, request.RecurringDescription, User.GetUserId()), ct));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => Ok(await mediator.Send(new DeleteScheduleCommand(id, User.GetUserId()), ct));
}

public record CreateScheduleRequest(
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription);

public record UpdateScheduleRequest(
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription);
