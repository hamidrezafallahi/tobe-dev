using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class ListSessionRecordingsQueryHandler(IUnitOfWork db)
    : IRequestHandler<ListSessionRecordingsQuery, ServiceResult<List<SessionRecordingListItemDto>>>,
      IRequestHandler<ListSessionRecordingsPageQuery, ServiceResult<SessionRecordingPageDto>>
{
    private const int Take = 300;

    public async Task<ServiceResult<List<SessionRecordingListItemDto>>> Handle(ListSessionRecordingsQuery request, CancellationToken cancellationToken)
    {
        var query = await VisibleRecordings(request.UserId, cancellationToken);
        var rows = await Project(InClass(query, request.ClassId), 0, Take).ToListAsync(cancellationToken);
        return ServiceResult<List<SessionRecordingListItemDto>>.Ok(rows);
    }

    public async Task<ServiceResult<SessionRecordingPageDto>> Handle(ListSessionRecordingsPageQuery request, CancellationToken cancellationToken)
    {
        var query = await VisibleRecordings(request.UserId, cancellationToken);
        var classes = await query.GroupBy(r => new { r.LiveSession.ClassId, r.LiveSession.Class.Title })
            .OrderByDescending(group => group.Max(r => r.StartedAt)).ThenByDescending(group => group.Key.ClassId)
            .Select(group => new SessionRecordingClassDto(group.Key.ClassId, group.Key.Title, group.Count()))
            .ToListAsync(cancellationToken);
        var total = classes.Where(c => request.ClassId == null || c.Id == request.ClassId).Sum(c => c.Count);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var page = Math.Clamp(request.Page, 1, total == 0 ? 1 : (total - 1) / size + 1);
        var rows = await Project(InClass(query, request.ClassId), (page - 1) * size, size).ToListAsync(cancellationToken);
        return ServiceResult<SessionRecordingPageDto>.Ok(new(rows, total, page, size, classes));
    }

    private async Task<IQueryable<SessionRecording>> VisibleRecordings(int userId, CancellationToken cancellationToken)
    {
        var role = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Role!.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var all = RoleNames.HasDirectorAccess(role);

        var query = db.SessionRecordings.AsNoTracking()
            .Where(r => r.Status != RecordingStatus.Failed || r.SizeBytes > 0);
        if (!all)
            query = query.Where(r => r.LiveSession.TeacherUserId == userId || r.LiveSession.Class.TeacherUserId == userId);
        return query;
    }

    private static IQueryable<SessionRecording> InClass(IQueryable<SessionRecording> query, int? classId) =>
        classId is int id ? query.Where(r => r.LiveSession.ClassId == id) : query;

    private static IQueryable<SessionRecordingListItemDto> Project(IQueryable<SessionRecording> query, int offset, int size) =>
        query.OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Skip(offset).Take(size)
            .Select(r => new SessionRecordingListItemDto(
                r.Id,
                r.LiveSessionId,
                r.LiveSession.ClassId,
                r.LiveSession.Class.Title,
                r.LiveSession.Class.Level,
                (r.LiveSession.Teacher.FirstName + " " + r.LiveSession.Teacher.LastName),
                r.LiveSession.StartedAt,
                r.StartedAt,
                r.EndedAt,
                r.Status.ToString(),
                r.MimeType,
                r.SizeBytes,
                r.DurationSeconds,
                r.FailureReason));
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
