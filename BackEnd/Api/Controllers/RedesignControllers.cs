using Common;
using Api.Hubs;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Classroom;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/SessionFeedback")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public sealed class SessionFeedbackInboxController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct, int page = 1, int pageSize = 20)
        => (await mediator.Send(new GetSessionFeedbackInboxQuery(page, pageSize), ct)).ToActionResult();
}

/// <summary>Live-class extras around a session: pre-join lobby, lesson agenda, pinned words and grammar, after-class summary and rating.</summary>
[ApiController]
[Route("api/LiveSessions/{sessionId:int}")]
[Authorize]
public class LiveSessionExtrasController(
    IMediator mediator,
    IUnitOfWork db,
    IHubContext<ClassroomHub> hub) : ControllerBase
{
    [HttpGet("lobby")]
    [GuestAccess]
    public async Task<IActionResult> Lobby(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionLobbyQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("summary")]
    [GuestAccess]
    public async Task<IActionResult> Summary(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionSummaryQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("agenda")]
    [GuestAccess]
    public async Task<IActionResult> Agenda(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionAgendaQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("agenda")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> SetAgenda(int sessionId, [FromBody] SetAgendaRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new SetSessionAgendaCommand(
            sessionId, userId.Value, request.Topic,
            (request.Steps ?? []).Select(s => new AgendaStepInput(s.Title ?? string.Empty, s.Minutes)).ToList()), ct);
        if (result.IsSuccess && result.Data is not null)
        {
            var roomCode = await db.LiveSessions.AsNoTracking()
                .Where(s => s.Id == sessionId)
                .Select(s => s.RoomCode)
                .FirstOrDefaultAsync(ct);
            if (roomCode is not null)
                await ClassroomHub.BroadcastAgendaAsync(hub, roomCode, result.Data);
        }
        return result.ToActionResult();
    }

    /// <summary>Files panel of the live room: the class files.</summary>
    [HttpGet("files")]
    [GuestAccess]
    public async Task<IActionResult> Files(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionFilesQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Anyone in the room uploads a file for the class; everyone's Files panel refreshes.</summary>
    [HttpPost("files")]
    [RequestSizeLimit(LibraryFileStore.MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LibraryFileStore.MaxUploadBytes)]
    public async Task<IActionResult> UploadFile(
        int sessionId,
        [FromForm] UploadLibraryFileRequest request,
        [FromServices] IWebHostEnvironment env,
        [FromServices] ILogger<LiveSessionExtrasController> logger,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (request.File is null || request.File.Length <= 0)
            return ServiceResult<object>.Failed("File is required.").ToActionResult();

        var title = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = Path.GetFileNameWithoutExtension(request.File.FileName);
        if (string.IsNullOrWhiteSpace(title))
            title = "File";
        LibraryFileStore.TryResolveMediaType(request.MediaType, request.File.FileName, request.File.ContentType, out var mediaType);
        var mimeType = string.IsNullOrWhiteSpace(request.File.ContentType) ? "application/octet-stream" : request.File.ContentType;

        string filePath;
        try
        {
            filePath = await LibraryFileStore.SaveAsync(env, request.File, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Class file upload for session {SessionId} could not be saved to {UploadsRoot}",
                sessionId, LibraryFileStore.UploadsRoot(env));
            return ServiceResult<object>.Failed(LibraryFileStore.SaveFailedError, StatusCodes.Status500InternalServerError).ToActionResult();
        }
        var result = await mediator.Send(new AddSessionFileCommand(
            sessionId, userId.Value, title[..Math.Min(title.Length, 200)], mediaType, filePath, mimeType), ct);
        if (!result.IsSuccess)
            LibraryFileStore.TryDelete(env, filePath);
        else if (await RoomCodeAsync(sessionId, ct) is { } roomCode)
            await ClassroomHub.BroadcastFilesChangedAsync(hub, roomCode);
        return result.ToActionResult();
    }

    /// <summary>Teacher removes a file from the class; it stops if it was playing or shown.</summary>
    [HttpDelete("files/{libraryItemId:int}")]
    public async Task<IActionResult> RemoveFile(
        int sessionId, int libraryItemId, [FromServices] IServerMediaPlayer serverMedia, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new RemoveSessionFileCommand(sessionId, userId.Value, libraryItemId), ct);
        if (result.IsSuccess && await RoomCodeAsync(sessionId, ct) is { } roomCode)
        {
            await ClassroomHub.StopRemovedFileAsync(hub, roomCode, sessionId, libraryItemId, serverMedia);
            await ClassroomHub.BroadcastFilesChangedAsync(hub, roomCode);
        }
        return result.ToActionResult();
    }

    private Task<string?> RoomCodeAsync(int sessionId, CancellationToken ct) =>
        db.LiveSessions.AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => s.RoomCode)
            .FirstOrDefaultAsync(ct);

    [HttpGet("vocabulary")]
    [GuestAccess]
    public async Task<IActionResult> Vocabulary(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionVocabularyQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Save one pinned word (vocabularyItemId) or all words of the session into "My words".</summary>
    [HttpPost("vocabulary/save")]
    [GuestAccess]
    public async Task<IActionResult> SaveWords(int sessionId, [FromQuery] int? vocabularyItemId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SaveSessionWordsCommand(userId.Value, sessionId, vocabularyItemId), ct)).ToActionResult();
    }

    [HttpGet("grammar")]
    [GuestAccess]
    public async Task<IActionResult> Grammar(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionGrammarQuery(sessionId, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Save one pinned lesson (grammarItemId) or all lessons of the session into "My grammar".</summary>
    [HttpPost("grammar/save")]
    [GuestAccess]
    public async Task<IActionResult> SaveGrammar(int sessionId, [FromQuery] int? grammarItemId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SaveSessionGrammarCommand(userId.Value, sessionId, grammarItemId), ct)).ToActionResult();
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> Feedback(int sessionId, [FromBody] SessionFeedbackRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SubmitSessionFeedbackCommand(
            sessionId, userId.Value, request.Rating, request.Tags, request.Comment), ct)).ToActionResult();
    }

    [HttpGet("feedback")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> FeedbackReport(int sessionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetSessionFeedbackReportQuery(sessionId, userId.Value), ct)).ToActionResult();
    }
}

/// <summary>Personal word bank with spaced-repetition flashcards.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WordBankController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool due = false, [FromQuery] int take = 200, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetWordBankQuery(userId.Value, due, take), ct)).ToActionResult();
    }

    [HttpGet("stats")]
    public async Task<IActionResult> Stats(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetWordBankStatsQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    public async Task<IActionResult> Add([FromBody] StudentWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new AddStudentWordCommand(
            userId.Value, request.Word ?? string.Empty, request.Meaning, request.Ipa, request.Example), ct)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] StudentWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateStudentWordCommand(
            userId.Value, id, request.Meaning, request.Example, request.Ipa), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/review")]
    public async Task<IActionResult> Review(int id, [FromBody] WordReviewRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        if (!Enum.TryParse<WordReviewResult>(request.Result, true, out var result) || !Enum.IsDefined(result))
            return ServiceResult<object>.Failed("Result must be again, hard or easy.").ToActionResult();
        return (await mediator.Send(new ReviewStudentWordCommand(userId.Value, id, result), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteStudentWordCommand(userId.Value, id), ct)).ToActionResult();
    }
}

/// <summary>"My grammar": lessons pinned in classes the student attended (or saved by them), with the full text to read.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class GrammarBankController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetGrammarBankQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetGrammarBankLessonQuery(userId.Value, id), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteStudentGrammarCommand(userId.Value, id), ct)).ToActionResult();
    }
}

/// <summary>Dashboard top-bar search, scoped by role.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SearchController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GlobalSearchQuery(userId.Value, q ?? string.Empty), ct)).ToActionResult();
    }
}

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff}")]
public class StaffDashboardController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetStaffDashboardQuery(userId.Value), ct)).ToActionResult();
    }
}

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.Teacher)]
public class TeacherDashboardController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetTeacherDashboardQuery(userId.Value), ct)).ToActionResult();
    }
}

/// <summary>Public week view of classes with seats left (Saturday-first week).</summary>
[ApiController]
[Route("api/[controller]")]
public class PublicScheduleController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromQuery] DateOnly? from, CancellationToken ct)
        => (await mediator.Send(new GetPublicScheduleQuery(from), ct)).ToActionResult();
}

/// <summary>Calendar actions on concrete sessions: make-up and cancel.</summary>
[ApiController]
[Route("api/Occurrences")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
public class OccurrenceActionsController(IMediator mediator) : ControllerBase
{
    [HttpPost("makeup")]
    public async Task<IActionResult> Makeup([FromBody] MakeupOccurrenceRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateMakeupOccurrenceCommand(
            userId.Value, request.ClassId, request.StartsAtUtc, request.EndsAtUtc, request.Title), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CancelOccurrenceCommand(userId.Value, id), ct)).ToActionResult();
    }
}

/// <summary>Students tick learning-path items as done.</summary>
[ApiController]
[Route("api/Modules/items/{itemId:int}/complete")]
[Authorize(Roles = RoleNames.Student)]
public class ModuleItemCompletionController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Complete(int itemId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetModuleItemCompletionCommand(userId.Value, itemId, true), ct)).ToActionResult();
    }

    [HttpDelete]
    public async Task<IActionResult> Undo(int itemId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetModuleItemCompletionCommand(userId.Value, itemId, false), ct)).ToActionResult();
    }
}

public record AgendaStepRequest(string? Title, int Minutes);
public record SetAgendaRequest(string? Topic, List<AgendaStepRequest>? Steps);
public record SessionFeedbackRequest(int Rating, List<string>? Tags, string? Comment);
public record StudentWordRequest(string? Word, string? Meaning, string? Ipa, string? Example);
public record WordReviewRequest(string? Result);
public record MakeupOccurrenceRequest(int ClassId, DateTime StartsAtUtc, DateTime EndsAtUtc, string? Title);
