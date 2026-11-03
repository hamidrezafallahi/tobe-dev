using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class ListSessionRecordingsQueryHandler(IUnitOfWork db)
    : IRequestHandler<ListSessionRecordingsQuery, ServiceResult<List<SessionRecordingListItemDto>>>
{
    private const int Take = 300;

    public async Task<ServiceResult<List<SessionRecordingListItemDto>>> Handle(ListSessionRecordingsQuery request, CancellationToken cancellationToken)
    {
        var role = await db.Users.AsNoTracking()
            .Where(u => u.Id == request.UserId)
            .Select(u => u.Role!.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var all = RoleNames.HasDirectorAccess(role);

        var query = db.SessionRecordings.AsNoTracking()
            .Where(r => r.Status != RecordingStatus.Failed || r.SizeBytes > 0);
        if (!all)
            query = query.Where(r => r.LiveSession.TeacherUserId == request.UserId || r.LiveSession.Class.TeacherUserId == request.UserId);
        if (request.ClassId is int classId)
            query = query.Where(r => r.LiveSession.ClassId == classId);

        var rows = await query
            .OrderByDescending(r => r.StartedAt)
            .Take(Take)
            .Select(r => new SessionRecordingListItemDto(
                r.Id,
                r.LiveSessionId,
                r.LiveSession.ClassId,
                r.LiveSession.Class.Title,
                r.LiveSession.Class.Level,
                r.LiveSession.Teacher.FullName,
                r.LiveSession.StartedAt,
                r.StartedAt,
                r.EndedAt,
                r.Status.ToString(),
                r.MimeType,
                r.SizeBytes,
                r.DurationSeconds,
                r.FailureReason))
            .ToListAsync(cancellationToken);
        return ServiceResult<List<SessionRecordingListItemDto>>.Ok(rows);
    }
}

public class GetSessionRecordingFileQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionRecordingFileQuery, ServiceResult<SessionRecordingFileDto>>
{
    public async Task<ServiceResult<SessionRecordingFileDto>> Handle(GetSessionRecordingFileQuery request, CancellationToken cancellationToken)
    {
        var recording = await db.SessionRecordings.AsNoTracking()
            .Include(r => r.LiveSession).ThenInclude(s => s.Class)
            .FirstOrDefaultAsync(r => r.Id == request.RecordingId, cancellationToken);
        if (recording is null || recording.SizeBytes <= 0)
            return ServiceResult<SessionRecordingFileDto>.NotFound("Recording not found.");
        if (!await SessionRecordings.CanWatchAsync(db, recording.LiveSession, request.UserId, cancellationToken))
            return ServiceResult<SessionRecordingFileDto>.Forbidden("Only the class teacher or a director can watch this recording.");

        var ext = recording.MimeType == "video/mp4" ? "mp4" : "webm";
        var name = $"class-{recording.LiveSession.ClassId}-session-{recording.LiveSessionId}-{recording.StartedAt:yyyyMMdd-HHmm}.{ext}";
        return ServiceResult<SessionRecordingFileDto>.Ok(new SessionRecordingFileDto(recording.FilePath, recording.MimeType, name));
    }
}
