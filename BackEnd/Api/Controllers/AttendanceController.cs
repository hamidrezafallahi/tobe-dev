using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Attendance;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
public class AttendanceController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetRoster([FromQuery] int occurrenceId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (occurrenceId <= 0)
            return ServiceResult<object>.Failed("occurrenceId is required.").ToActionResult();
        return (await mediator.Send(new GetOccurrenceAttendanceQuery(occurrenceId, userId.Value), ct))
            .ToActionResult();
    }

    [HttpGet("suggestions")]
    public async Task<IActionResult> Suggestions([FromQuery] int occurrenceId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (occurrenceId <= 0)
            return ServiceResult<object>.Failed("occurrenceId is required.").ToActionResult();
        return (await mediator.Send(new GetLiveAttendanceSuggestionsQuery(occurrenceId, userId.Value), ct))
            .ToActionResult();
    }

    [HttpPost("confirm-suggestions")]
    public async Task<IActionResult> ConfirmSuggestions(
        [FromBody] ConfirmAttendanceSuggestionsRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ConfirmLiveAttendanceSuggestionsCommand(
            request.OccurrenceId,
            request.StudentUserIds,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPut]
    public async Task<IActionResult> Mark([FromBody] MarkAttendanceRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new MarkAttendanceCommand(
            request.OccurrenceId,
            request.StudentUserId,
            request.Status,
            request.Note,
            userId.Value), ct)).ToActionResult();
    }

    /// <summary>P025 — Staff class attendance table (JSON).</summary>
    [HttpGet("report")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Report(
        [FromQuery] int classId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();
        return (await mediator.Send(new GetClassAttendanceReportQuery(classId, fromUtc, toUtc, userId.Value), ct))
            .ToActionResult();
    }

    /// <summary>P025 — Staff class attendance CSV download.</summary>
    [HttpGet("report.csv")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> ReportCsv(
        [FromQuery] int classId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (classId <= 0)
            return ServiceResult<object>.Failed("classId is required.").ToActionResult();

        var result = await mediator.Send(
            new GetClassAttendanceReportQuery(classId, fromUtc, toUtc, userId.Value), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();

        var csv = ClassAttendanceReportBuilder.ToCsv(result.Data);
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(csv))
            .ToArray();
        var fileName = $"attendance-class-{classId}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}

public record MarkAttendanceRequest(
    int OccurrenceId,
    int StudentUserId,
    string Status,
    string? Note);

public record ConfirmAttendanceSuggestionsRequest(
    int OccurrenceId,
    List<int>? StudentUserIds);
