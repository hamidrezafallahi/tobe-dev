using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class StartRecordingFileCommandHandler(IUnitOfWork db, IRecordingFileStore files, IOptions<RecordingOptions> options)
    : IRequestHandler<StartRecordingFileCommand, ServiceResult<SessionRecordingChangeDto>>
{
    public async Task<ServiceResult<SessionRecordingChangeDto>> Handle(StartRecordingFileCommand request, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return ServiceResult<SessionRecordingChangeDto>.Conflict(
                "Class recording is turned off on this server (Recordings__Mode=off).");

        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionRecordingChangeDto>.NotFound("Session not found.");
        if (!SessionRecordings.IsTeacher(session, request.UserId))
            return ServiceResult<SessionRecordingChangeDto>.Forbidden("Only the teacher can record the class.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<SessionRecordingChangeDto>.Conflict("Session is closed.");

        // "video/webm;codecs=vp9,opus" → "video/webm"
        var mime = (request.MimeType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (mime is not ("video/webm" or "video/mp4"))
            return ServiceResult<SessionRecordingChangeDto>.Failed("Recording type must be video/webm or video/mp4.");

        // A recording left open (page reloaded, browser closed) keeps what reached the server.
        await SessionRecordings.FinishOpenAsync(db, files, session, "The recorder disconnected before stopping.", request.UserId, cancellationToken);

        string path;
        try
        {
            path = files.Create(session.Id, mime == "video/mp4" ? ".mp4" : ".webm");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult<SessionRecordingChangeDto>.Failed(
                "The server could not create the recording file. Check that the recordings folder is writable.", 500);
        }

        try
        {
            var recording = SessionRecording.Start(session.Id, request.UserId, mime, path);
            db.SessionRecordings.Add(recording);
            session.StartRecording(request.UserId);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<SessionRecordingChangeDto>.Ok(new SessionRecordingChangeDto(
                SessionRecordings.ToDto(recording), LiveSessionMaps.ToDto(session)));
        }
        catch (DomainException ex)
        {
            files.Delete(path);
            return ServiceResult<SessionRecordingChangeDto>.Conflict(ex.Message);
        }
    }
}

public class AppendRecordingChunkCommandHandler(IUnitOfWork db, IRecordingFileStore files)
    : IRequestHandler<AppendRecordingChunkCommand, ServiceResult<SessionRecordingChunkDto>>
{
    public async Task<ServiceResult<SessionRecordingChunkDto>> Handle(AppendRecordingChunkCommand request, CancellationToken cancellationToken)
    {
        var recording = await db.SessionRecordings
            .FirstOrDefaultAsync(r => r.Id == request.RecordingId && r.LiveSessionId == request.SessionId, cancellationToken);
        if (recording is null)
            return ServiceResult<SessionRecordingChunkDto>.NotFound("Recording not found.");
        if (recording.StartedByUserId != request.UserId)
            return ServiceResult<SessionRecordingChunkDto>.Forbidden("Only the teacher who started it can add to this recording.");
        if (recording.Status != RecordingStatus.Pending)
            return ServiceResult<SessionRecordingChunkDto>.Conflict("Recording has ended.");

        long? size;
        try
        {
            size = await files.WriteAtAsync(recording.FilePath, request.Offset, request.Content, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult<SessionRecordingChunkDto>.Failed("The server could not save this part of the recording.", 500);
        }
        if (size is null)
            return ServiceResult<SessionRecordingChunkDto>.Conflict(
                $"A part is missing: the recording continues at byte {files.Length(recording.FilePath)}.");

        try
        {
            recording.AddChunk(size.Value, request.UserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<SessionRecordingChunkDto>.Conflict(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<SessionRecordingChunkDto>.Ok(new SessionRecordingChunkDto(recording.Id, recording.SizeBytes));
    }
}

public class FinishRecordingFileCommandHandler(IUnitOfWork db, IRecordingFileStore files)
    : IRequestHandler<FinishRecordingFileCommand, ServiceResult<SessionRecordingChangeDto>>
{
    public async Task<ServiceResult<SessionRecordingChangeDto>> Handle(FinishRecordingFileCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionRecordingChangeDto>.NotFound("Session not found.");
        var recording = await db.SessionRecordings
            .FirstOrDefaultAsync(r => r.Id == request.RecordingId && r.LiveSessionId == request.SessionId, cancellationToken);
        if (recording is null)
            return ServiceResult<SessionRecordingChangeDto>.NotFound("Recording not found.");
        if (recording.StartedByUserId != request.UserId)
            return ServiceResult<SessionRecordingChangeDto>.Forbidden("Only the teacher who started it can stop this recording.");

        // Closing the class may already have ended it; stopping again just reports the result.
        if (recording.Status == RecordingStatus.Pending)
        {
            recording.Finish(files.Length(recording.FilePath), request.DurationSeconds, request.Note, request.UserId);
            var othersOpen = await db.SessionRecordings.AnyAsync(
                r => r.LiveSessionId == session.Id && r.Id != recording.Id && r.Status == RecordingStatus.Pending,
                cancellationToken);
            if (!othersOpen && session.RecordingStatus == RecordingStatus.Pending)
            {
                if (recording.Status == RecordingStatus.Available)
                    session.CompleteRecording(recording.FilePath, request.UserId);
                else
                    session.FailRecording(recording.FailureReason, request.UserId);
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<SessionRecordingChangeDto>.Ok(new SessionRecordingChangeDto(
            SessionRecordings.ToDto(recording), LiveSessionMaps.ToDto(session)));
    }
}

public class DeleteSessionRecordingCommandHandler(IUnitOfWork db, IRecordingFileStore files)
    : IRequestHandler<DeleteSessionRecordingCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteSessionRecordingCommand request, CancellationToken cancellationToken)
    {
        var recording = await db.SessionRecordings
            .Include(r => r.LiveSession).ThenInclude(s => s.Class)
            .FirstOrDefaultAsync(r => r.Id == request.RecordingId, cancellationToken);
        if (recording is null)
            return ServiceResult<object>.NotFound("Recording not found.");
        if (!await SessionRecordings.CanWatchAsync(db, recording.LiveSession, request.UserId, cancellationToken))
            return ServiceResult<object>.Forbidden("Only the class teacher or a director can delete a recording.");
        if (recording.Status == RecordingStatus.Pending)
            return ServiceResult<object>.Conflict("Stop the recording before deleting it.");

        recording.Delete(request.UserId);
        await db.SaveChangesAsync(cancellationToken);
        files.Delete(recording.FilePath);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
