using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public record OpenLiveSessionCommand(int ClassId, int TeacherUserId) : IRequest<ServiceResult<LiveSessionDto>>;

public class OpenLiveSessionCommandHandler(IAppDbContext db) : IRequestHandler<OpenLiveSessionCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(OpenLiveSessionCommand request, CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .Include(c => c.Teacher)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<LiveSessionDto>.Failed("Class not found.");

        if (courseClass.TeacherUserId is not null
            && courseClass.TeacherUserId != request.TeacherUserId)
        {
            // Director/Developer can open on behalf of the class teacher
            var opener = await db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == request.TeacherUserId, cancellationToken);
            var roleName = opener?.Role?.Name ?? string.Empty;
            var isElevated =
                roleName.Equals(RoleNames.Director, StringComparison.OrdinalIgnoreCase)
                || roleName.Equals(RoleNames.Developer, StringComparison.OrdinalIgnoreCase);
            if (!isElevated)
                return ServiceResult<LiveSessionDto>.Failed("Only the assigned teacher can open this session.");
        }

        var teacher = await db.Users.FirstOrDefaultAsync(u => u.Id == request.TeacherUserId, cancellationToken);
        if (teacher is null)
            return ServiceResult<LiveSessionDto>.Failed("Teacher not found.");

        var existingOpen = await db.LiveSessions
            .AnyAsync(s => s.ClassId == request.ClassId && s.Status == LiveSessionStatus.Open, cancellationToken);
        if (existingOpen)
            return ServiceResult<LiveSessionDto>.Failed("An open session already exists for this class.");

        var session = LiveSession.Create(request.ClassId, request.TeacherUserId, request.TeacherUserId);
        db.LiveSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        // P024: link today's occurrence (UTC day) so attendance suggestions resolve the live room.
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var dayStart = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        var occurrence = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == request.ClassId
                        && o.Status != OccurrenceStatus.Cancelled
                        && o.LiveSessionId == null
                        && o.StartsAtUtc >= dayStart
                        && o.StartsAtUtc < dayEnd)
            .OrderBy(o => o.StartsAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (occurrence is not null)
        {
            occurrence.AttachLiveSession(session.Id, request.TeacherUserId);
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<LiveSessionDto>.Ok(new LiveSessionDto(
            session.Id, session.ClassId, courseClass.Title, session.TeacherUserId, teacher.FullName,
            session.Status.ToString(), session.StartedAt, session.EndedAt, session.MaxParticipants,
            session.RoomCode, 0));
    }
}

public record CloseLiveSessionCommand(int SessionId, int TeacherUserId) : IRequest<ServiceResult<LiveSessionDto>>;

public class CloseLiveSessionCommandHandler(IAppDbContext db) : IRequestHandler<CloseLiveSessionCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(CloseLiveSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
        {
            var closer = await db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == request.TeacherUserId, cancellationToken);
            var roleName = closer?.Role?.Name ?? string.Empty;
            var isElevated =
                roleName.Equals(RoleNames.Director, StringComparison.OrdinalIgnoreCase)
                || roleName.Equals(RoleNames.Developer, StringComparison.OrdinalIgnoreCase);
            if (!isElevated)
                return ServiceResult<LiveSessionDto>.Forbidden("Only the session teacher can close it.");
        }

        try
        {
            session.Close(request.TeacherUserId);
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        foreach (var p in session.Participants.Where(p => p.IsPresent))
            p.Leave(request.TeacherUserId);

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LiveSessionDto>.Ok(Map(session));
    }

    private static LiveSessionDto Map(LiveSession session) => new(
        session.Id, session.ClassId, session.Class.Title, session.TeacherUserId, session.Teacher.FullName,
        session.Status.ToString(), session.StartedAt, session.EndedAt, session.MaxParticipants,
        session.RoomCode, session.Participants.Count(p => p.IsPresent));
}

public record JoinLiveSessionCommand(int SessionId, int UserId) : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public class JoinLiveSessionCommandHandler(IAppDbContext db) : IRequestHandler<JoinLiveSessionCommand, ServiceResult<LiveSessionParticipantDto>>
{
    public async Task<ServiceResult<LiveSessionParticipantDto>> Handle(JoinLiveSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionParticipantDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<LiveSessionParticipantDto>.Conflict("Session is closed.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<LiveSessionParticipantDto>.NotFound("User not found.");

        var enrolled = await db.ClassEnrollments.AnyAsync(
            e => e.ClassId == session.ClassId
                 && e.StudentUserId == request.UserId
                 && e.Status == EnrollmentStatus.Active,
            cancellationToken);

        if (!CanJoinAv(user, session, enrolled))
            return ServiceResult<LiveSessionParticipantDto>.Forbidden(
                "Only the class teacher, an enrolled student, or the director can join this session.");

        var existingPresent = session.Participants.FirstOrDefault(p => p.UserId == request.UserId && p.IsPresent);
        if (existingPresent is not null)
        {
            return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(existingPresent, user.FullName));
        }

        var previous = session.Participants.FirstOrDefault(p => p.UserId == request.UserId);
        if (previous is not null)
        {
            previous.Rejoin(request.UserId);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(previous, user.FullName));
        }

        var active = session.Participants.Count(p => p.IsPresent);
        if (active >= session.MaxParticipants)
            return ServiceResult<LiveSessionParticipantDto>.Conflict("Room is full (max 10 participants).");

        var participant = LiveSessionParticipant.Create(session.Id, request.UserId, request.UserId);
        db.LiveSessionParticipants.Add(participant);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(participant, user.FullName));
    }

    /// <summary>
    /// Staff never joins AV (R06). Teacher of this class, enrolled student, session opener, or Director may join.
    /// </summary>
    internal static bool CanJoinAv(User user, LiveSession session, bool enrolled)
    {
        var role = user.Role?.Name ?? string.Empty;
        if (role.Equals(RoleNames.Staff, StringComparison.OrdinalIgnoreCase))
            return false;

        if (session.TeacherUserId == user.Id)
            return true;
        if (session.Class?.TeacherUserId == user.Id)
            return true;
        if (enrolled)
            return true;
        if (role.Equals(RoleNames.Director, StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static LiveSessionParticipantDto MapParticipant(LiveSessionParticipant p, string fullName) => new(
        p.Id, p.LiveSessionId, p.UserId, fullName, p.HasAudio, p.HasVideo, p.JoinedAt, p.LeftAt);
}

public record LeaveLiveSessionCommand(int SessionId, int UserId) : IRequest<ServiceResult<object>>;

public class LeaveLiveSessionCommandHandler(IAppDbContext db) : IRequestHandler<LeaveLiveSessionCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(LeaveLiveSessionCommand request, CancellationToken cancellationToken)
    {
        var participant = await db.LiveSessionParticipants
            .FirstOrDefaultAsync(p => p.LiveSessionId == request.SessionId && p.UserId == request.UserId && p.LeftAt == null, cancellationToken);
        if (participant is null)
            return ServiceResult<object>.Failed("Participant not found in session.");

        participant.Leave(request.UserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { left = true });
    }
}

public record ListActiveLiveSessionsQuery : IRequest<ServiceResult<List<LiveSessionDto>>>;

public class ListActiveLiveSessionsQueryHandler(IAppDbContext db)
    : IRequestHandler<ListActiveLiveSessionsQuery, ServiceResult<List<LiveSessionDto>>>
{
    public async Task<ServiceResult<List<LiveSessionDto>>> Handle(ListActiveLiveSessionsQuery request, CancellationToken cancellationToken)
    {
        var items = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .Where(s => s.Status == LiveSessionStatus.Open)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new LiveSessionDto(
                s.Id, s.ClassId, s.Class.Title, s.TeacherUserId, s.Teacher.FullName,
                s.Status.ToString(), s.StartedAt, s.EndedAt, s.MaxParticipants, s.RoomCode,
                s.Participants.Count(p => p.LeftAt == null)))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LiveSessionDto>>.Ok(items);
    }
}

public record SetParticipantMediaCommand(int SessionId, int TeacherUserId, int UserId, bool HasAudio, bool HasVideo)
    : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public class SetParticipantMediaCommandHandler(IAppDbContext db)
    : IRequestHandler<SetParticipantMediaCommand, ServiceResult<LiveSessionParticipantDto>>
{
    public async Task<ServiceResult<LiveSessionParticipantDto>> Handle(SetParticipantMediaCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Only the teacher can change media permissions.");

        var participant = await db.LiveSessionParticipants
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.LiveSessionId == request.SessionId && p.UserId == request.UserId && p.LeftAt == null, cancellationToken);
        if (participant is null)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Participant not found.");

        participant.SetMediaPermission(request.HasAudio, request.HasVideo, request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LiveSessionParticipantDto>.Ok(new LiveSessionParticipantDto(
            participant.Id, participant.LiveSessionId, participant.UserId, participant.User.FullName,
            participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt));
    }
}

public record SaveChatMessageCommand(int SessionId, int UserId, string Body) : IRequest<ServiceResult<ChatMessageDto>>;

public class SaveChatMessageCommandHandler(IAppDbContext db) : IRequestHandler<SaveChatMessageCommand, ServiceResult<ChatMessageDto>>
{
    public async Task<ServiceResult<ChatMessageDto>> Handle(SaveChatMessageCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<ChatMessageDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<ChatMessageDto>.Conflict("Session is closed.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<ChatMessageDto>.Failed("User not found.");

        var message = ChatMessage.Create(request.SessionId, request.UserId, request.Body, request.UserId);
        db.ChatMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ChatMessageDto>.Ok(new ChatMessageDto(
            message.Id, message.LiveSessionId, message.UserId, user.FullName, message.Body, message.SentAt));
    }
}
