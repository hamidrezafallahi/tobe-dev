using Common;
using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Api.Controllers;

/// <summary>
/// Class recordings. The teacher's browser records the room as the teacher sees it and uploads it in parts
/// (start → chunk… → finish); teachers and management watch them on the Recordings page.
/// </summary>
[ApiController]
[Authorize]
public class RecordingsController(IMediator mediator, IRecordingFileStore files, IHubContext<ClassroomHub> hub) : ControllerBase
{
    /// <summary>Largest part accepted in one request; the recorder sends one every few seconds (a few MB).</summary>
    private const long MaxChunkBytes = 64L * 1024 * 1024;

    [HttpPost("api/LiveSessions/{sessionId:int}/recordings")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Start(int sessionId, [FromBody] StartRecordingRequest? request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new StartRecordingFileCommand(sessionId, userId.Value, request?.MimeType), ct);
        if (result.IsSuccess && result.Data is not null)
            await BroadcastAsync(result.Data);
        return result.ToActionResult();
    }

    /// <summary>One recorded part as the raw request body; <paramref name="offset"/> is where it starts in the file.</summary>
    [HttpPut("api/LiveSessions/{sessionId:int}/recordings/{recordingId:int}/chunk")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    [RequestSizeLimit(MaxChunkBytes)]
    public async Task<IActionResult> Chunk(int sessionId, int recordingId, [FromQuery] long offset, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (Request.ContentLength is null or <= 0)
            return ServiceResult<object>.Failed("The part is empty.").ToActionResult();
        return (await mediator.Send(new AppendRecordingChunkCommand(sessionId, recordingId, userId.Value, offset, Request.Body), ct))
            .ToActionResult();
    }

    [HttpPost("api/LiveSessions/{sessionId:int}/recordings/{recordingId:int}/finish")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Finish(int sessionId, int recordingId, [FromBody] FinishRecordingRequest? request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new FinishRecordingFileCommand(
            sessionId, recordingId, userId.Value, request?.DurationSeconds ?? 0, request?.Note), ct);
        if (result.IsSuccess && result.Data is not null)
            await BroadcastAsync(result.Data);
        return result.ToActionResult();
    }

    [HttpGet("api/Recordings")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct, [FromQuery] int? page = null, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (page is int number)
            return (await mediator.Send(new ListSessionRecordingsPageQuery(userId.Value, classId, number, pageSize), ct)).ToActionResult();
        return (await mediator.Send(new ListSessionRecordingsQuery(userId.Value, classId), ct)).ToActionResult();
    }

    /// <summary>Streams the video with range support (seeking); <c>?download=true</c> saves it as a file.</summary>
    [HttpGet("api/Recordings/{id:int}/file")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> File(int id, [FromQuery] bool download, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new GetSessionRecordingFileQuery(id, userId.Value), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        var path = files.FullPath(result.Data.RelativePath);
        if (path is null)
            return ServiceResult<object>.NotFound("The recording file is missing on the server.").ToActionResult();
        return download
            ? PhysicalFile(path, result.Data.MimeType, result.Data.DownloadName, enableRangeProcessing: true)
            : PhysicalFile(path, result.Data.MimeType, enableRangeProcessing: true);
    }

    [HttpDelete("api/Recordings/{id:int}")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteSessionRecordingCommand(id, userId.Value), ct)).ToActionResult();
    }

    private Task BroadcastAsync(SessionRecordingChangeDto change) =>
        string.IsNullOrEmpty(change.Session.RoomCode)
            ? Task.CompletedTask
            : ClassroomHub.BroadcastRecordingChangedAsync(hub, change.Session.RoomCode, change.Session);
}

public record StartRecordingRequest(string? MimeType);
public record FinishRecordingRequest(int DurationSeconds, string? Note);
