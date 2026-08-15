using System.Collections.Concurrent;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public record OpenLiveSessionCommand(int ClassId, int TeacherUserId, int OccurrenceId)
    : IRequest<ServiceResult<LiveSessionDto>>;

public class OpenLiveSessionCommandHandler(IAppDbContext db) : IRequestHandler<OpenLiveSessionCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(OpenLiveSessionCommand request, CancellationToken cancellationToken)
    {
        if (request.OccurrenceId <= 0)
            return ServiceResult<LiveSessionDto>.Failed("Occurrence is required.");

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

        var occurrence = await db.ClassSessionOccurrences
            .FirstOrDefaultAsync(o => o.Id == request.OccurrenceId, cancellationToken);
        if (occurrence is null)
            return ServiceResult<LiveSessionDto>.NotFound("Occurrence not found.");
        if (occurrence.ClassId != request.ClassId)
            return ServiceResult<LiveSessionDto>.Failed("Occurrence does not belong to this class.");
        if (occurrence.Status == OccurrenceStatus.Cancelled)
            return ServiceResult<LiveSessionDto>.Conflict("Cannot open a live session for a cancelled occurrence.");
        if (occurrence.LiveSessionId is not null)
            return ServiceResult<LiveSessionDto>.Conflict("This occurrence already has a live session.");

        var existingOpen = await db.LiveSessions
            .AnyAsync(s => s.ClassId == request.ClassId && s.Status == LiveSessionStatus.Open, cancellationToken);
        if (existingOpen)
            return ServiceResult<LiveSessionDto>.Failed("An open session already exists for this class.");

        var session = LiveSession.Create(request.ClassId, request.TeacherUserId, request.TeacherUserId);
        db.LiveSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        // P079 — LiveSession must attach to Occurrence (no orphan live room).
        try
        {
            occurrence.AttachLiveSession(session.Id, request.TeacherUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LiveSessionDto>.Ok(new LiveSessionDto(
            session.Id, session.ClassId, courseClass.Title, session.TeacherUserId, teacher.FullName,
            session.Status.ToString(), session.StartedAt, session.EndedAt, session.MaxParticipants,
            session.RoomCode, 0, session.LockJoin, session.WaitingRoomEnabled, occurrence.Id,
            session.RecordingStatus.ToString(), session.RecordingStartedAt, session.RecordingEndedAt,
            session.RecordingPath, session.RecordingFailureReason));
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

        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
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

        var isSessionTeacher = session.TeacherUserId == request.UserId
            || session.Class?.TeacherUserId == request.UserId;
        var isDirector = (user.Role?.Name ?? "").Equals(RoleNames.Director, StringComparison.OrdinalIgnoreCase);
        if (session.LockJoin && !isSessionTeacher && !isDirector)
            return ServiceResult<LiveSessionParticipantDto>.Forbidden(
                "Join is locked. Only the teacher can admit participants until unlock.");

        var autoAdmit = !session.WaitingRoomEnabled || isSessionTeacher || isDirector;

        var existingPresent = session.Participants.FirstOrDefault(p => p.UserId == request.UserId && p.IsPresent);
        if (existingPresent is not null)
        {
            return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(existingPresent, user.FullName));
        }

        var previous = session.Participants.FirstOrDefault(p => p.UserId == request.UserId);
        if (previous is not null)
        {
            if (previous.IsKicked)
                return ServiceResult<LiveSessionParticipantDto>.Forbidden(
                    "You were removed from this session. Wait until the teacher unlocks join.");
            try
            {
                previous.Rejoin(admitted: autoAdmit, request.UserId);
            }
            catch (DomainException ex)
            {
                return ServiceResult<LiveSessionParticipantDto>.Forbidden(ex.Message);
            }
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(previous, user.FullName));
        }

        var active = session.Participants.Count(p => p.IsPresent);
        if (active >= session.MaxParticipants)
            return ServiceResult<LiveSessionParticipantDto>.Conflict("Room is full (10/10).");

        var participant = LiveSessionParticipant.Create(
            session.Id, request.UserId, admitted: autoAdmit, currentUserId: request.UserId);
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
        p.Id, p.LiveSessionId, p.UserId, fullName, p.HasAudio, p.HasVideo, p.JoinedAt, p.LeftAt, p.IsAdmitted);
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
        var sessions = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .Where(s => s.Status == LiveSessionStatus.Open)
            .OrderByDescending(s => s.StartedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LiveSessionDto>>.Ok(sessions.Select(s => LiveSessionMaps.ToDto(s)).ToList());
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
            participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt,
            participant.IsAdmitted));
    }
}

public record KickParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<object>>;

public class KickParticipantCommandHandler(IAppDbContext db, IAuditLogWriter auditLog)
    : IRequestHandler<KickParticipantCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(KickParticipantCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<object>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<object>.Forbidden("Only the teacher can kick participants.");
        if (request.TargetUserId == request.TeacherUserId)
            return ServiceResult<object>.Failed("Cannot kick yourself.");

        var participant = session.Participants
            .FirstOrDefault(p => p.UserId == request.TargetUserId && p.LeftAt == null)
            ?? session.Participants.FirstOrDefault(p => p.UserId == request.TargetUserId);
        if (participant is null)
            return ServiceResult<object>.NotFound("Participant not found.");

        var beforeKicked = participant.IsKicked;
        participant.MarkKicked(request.TeacherUserId);
        if (participant.IsPresent)
            participant.Leave(request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.WriteAsync(
            AuditActions.SessionKick,
            AuditEntityTypes.LiveSession,
            session.Id,
            request.TeacherUserId,
            before: new { TargetUserId = request.TargetUserId, IsKicked = beforeKicked },
            after: new { TargetUserId = request.TargetUserId, IsKicked = true },
            cancellationToken);

        return ServiceResult<object>.Ok(new { kicked = true, userId = request.TargetUserId });
    }
}

public record SetSessionLockJoinCommand(int SessionId, int TeacherUserId, bool LockJoin)
    : IRequest<ServiceResult<LiveSessionDto>>;

public class SetSessionLockJoinCommandHandler(IAppDbContext db)
    : IRequestHandler<SetSessionLockJoinCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(
        SetSessionLockJoinCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionDto>.Forbidden("Only the teacher can lock join.");

        try
        {
            if (!request.LockJoin)
                session.UnlockJoin(request.TeacherUserId);
            else
                session.SetLockJoin(true, request.TeacherUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
}

public record SetSessionWaitingRoomCommand(int SessionId, int TeacherUserId, bool Enabled)
    : IRequest<ServiceResult<LiveSessionDto>>;

public class SetSessionWaitingRoomCommandHandler(IAppDbContext db)
    : IRequestHandler<SetSessionWaitingRoomCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(
        SetSessionWaitingRoomCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionDto>.Forbidden("Only the teacher can change waiting room.");

        try
        {
            session.SetWaitingRoom(request.Enabled, request.TeacherUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
}

public record AdmitWaitingParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public class AdmitWaitingParticipantCommandHandler(IAppDbContext db)
    : IRequestHandler<AdmitWaitingParticipantCommand, ServiceResult<LiveSessionParticipantDto>>
{
    public async Task<ServiceResult<LiveSessionParticipantDto>> Handle(
        AdmitWaitingParticipantCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionParticipantDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionParticipantDto>.Forbidden("Only the teacher can admit participants.");

        var participant = await db.LiveSessionParticipants
            .Include(p => p.User)
            .FirstOrDefaultAsync(
                p => p.LiveSessionId == request.SessionId
                     && p.UserId == request.TargetUserId
                     && p.LeftAt == null,
                cancellationToken);
        if (participant is null)
            return ServiceResult<LiveSessionParticipantDto>.NotFound("Participant not found.");
        if (participant.IsAdmitted)
            return ServiceResult<LiveSessionParticipantDto>.Ok(new LiveSessionParticipantDto(
                participant.Id, participant.LiveSessionId, participant.UserId, participant.User.FullName,
                participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt,
                participant.IsAdmitted));

        try
        {
            participant.Admit(request.TeacherUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionParticipantDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<LiveSessionParticipantDto>.Ok(new LiveSessionParticipantDto(
            participant.Id, participant.LiveSessionId, participant.UserId, participant.User.FullName,
            participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt,
            participant.IsAdmitted));
    }
}

public record DenyWaitingParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<object>>;

public class DenyWaitingParticipantCommandHandler(IAppDbContext db)
    : IRequestHandler<DenyWaitingParticipantCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DenyWaitingParticipantCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<object>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<object>.Forbidden("Only the teacher can deny waiting participants.");

        var participant = await db.LiveSessionParticipants
            .FirstOrDefaultAsync(
                p => p.LiveSessionId == request.SessionId
                     && p.UserId == request.TargetUserId
                     && p.LeftAt == null,
                cancellationToken);
        if (participant is null)
            return ServiceResult<object>.NotFound("Participant not found.");
        if (participant.IsAdmitted)
            return ServiceResult<object>.Conflict("Participant is already in the room; use kick instead.");

        participant.Leave(request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { denied = true, userId = request.TargetUserId });
    }
}

public record SetHandRaisedCommand(int SessionId, int ActorUserId, int TargetUserId, bool Raised, bool ActorIsTeacher)
    : IRequest<ServiceResult<object>>;

public class SetHandRaisedCommandHandler(IAppDbContext db)
    : IRequestHandler<SetHandRaisedCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(SetHandRaisedCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<object>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<object>.Conflict("Session is closed.");

        if (request.Raised)
        {
            // Only self can raise
            if (request.ActorUserId != request.TargetUserId)
                return ServiceResult<object>.Forbidden("You can only raise your own hand.");
        }
        else
        {
            // Lower: self or teacher (acknowledge)
            var isSelf = request.ActorUserId == request.TargetUserId;
            var isTeacher = request.ActorIsTeacher && session.TeacherUserId == request.ActorUserId;
            if (!isSelf && !isTeacher)
                return ServiceResult<object>.Forbidden("Only self or teacher can lower a hand.");
        }

        var participant = await db.LiveSessionParticipants
            .FirstOrDefaultAsync(
                p => p.LiveSessionId == request.SessionId
                     && p.UserId == request.TargetUserId
                     && p.LeftAt == null,
                cancellationToken);
        if (participant is null)
            return ServiceResult<object>.NotFound("Participant not found.");

        try
        {
            if (request.Raised)
                participant.RaiseHand(request.ActorUserId);
            else
                participant.LowerHand(request.ActorUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<object>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new
        {
            userId = request.TargetUserId,
            handRaised = participant.IsHandRaised,
            acknowledgedByTeacher = !request.Raised
                && request.ActorUserId != request.TargetUserId
        });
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

        if (!ChatRateLimiter.TryAllow(request.SessionId, request.UserId))
            return ServiceResult<ChatMessageDto>.Conflict("Too many messages. Slow down.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<ChatMessageDto>.Failed("User not found.");

        try
        {
            var message = ChatMessage.Create(request.SessionId, request.UserId, request.Body, request.UserId);
            db.ChatMessages.Add(message);
            await db.SaveChangesAsync(cancellationToken);

            return ServiceResult<ChatMessageDto>.Ok(new ChatMessageDto(
                message.Id, message.LiveSessionId, message.UserId, user.FullName, message.Body, message.SentAt,
                message.IsHidden));
        }
        catch (DomainException ex)
        {
            return ServiceResult<ChatMessageDto>.Conflict(ex.Message);
        }
    }
}

public record HideChatMessageCommand(int SessionId, int TeacherUserId, int MessageId)
    : IRequest<ServiceResult<ChatMessageDto>>;

public class HideChatMessageCommandHandler(IAppDbContext db)
    : IRequestHandler<HideChatMessageCommand, ServiceResult<ChatMessageDto>>
{
    public async Task<ServiceResult<ChatMessageDto>> Handle(
        HideChatMessageCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<ChatMessageDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<ChatMessageDto>.Forbidden("Only the teacher can hide chat messages.");

        var message = await db.ChatMessages
            .Include(m => m.User)
            .FirstOrDefaultAsync(
                m => m.Id == request.MessageId && m.LiveSessionId == request.SessionId,
                cancellationToken);
        if (message is null)
            return ServiceResult<ChatMessageDto>.NotFound("Message not found.");

        message.Hide(request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ChatMessageDto>.Ok(new ChatMessageDto(
            message.Id, message.LiveSessionId, message.UserId, message.User.FullName, message.Body,
            message.SentAt, message.IsHidden));
    }
}

public record DeleteChatMessageCommand(int SessionId, int TeacherUserId, int MessageId)
    : IRequest<ServiceResult<object>>;

public class DeleteChatMessageCommandHandler(IAppDbContext db)
    : IRequestHandler<DeleteChatMessageCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteChatMessageCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<object>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<object>.Forbidden("Only the teacher can delete chat messages.");

        var message = await db.ChatMessages
            .FirstOrDefaultAsync(
                m => m.Id == request.MessageId && m.LiveSessionId == request.SessionId,
                cancellationToken);
        if (message is null)
            return ServiceResult<object>.NotFound("Message not found.");

        message.Delete(request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true, id = request.MessageId });
    }
}

/// <summary>P081 — teacher starts recording metadata (Pending).</summary>
public record StartSessionRecordingCommand(int SessionId, int TeacherUserId)
    : IRequest<ServiceResult<LiveSessionDto>>;

public class StartSessionRecordingCommandHandler(IAppDbContext db)
    : IRequestHandler<StartSessionRecordingCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(
        StartSessionRecordingCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionDto>.Forbidden("Only the teacher can start recording.");

        try
        {
            session.StartRecording(request.TeacherUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
}

/// <summary>P081 — stop recording → Available (path) or Failed.</summary>
public record StopSessionRecordingCommand(
    int SessionId,
    int TeacherUserId,
    bool Failed,
    string? Path,
    string? FailureReason)
    : IRequest<ServiceResult<LiveSessionDto>>;

public class StopSessionRecordingCommandHandler(IAppDbContext db)
    : IRequestHandler<StopSessionRecordingCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(
        StopSessionRecordingCommand request,
        CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionDto>.Forbidden("Only the teacher can stop recording.");

        try
        {
            if (request.Failed)
            {
                session.FailRecording(request.FailureReason, request.TeacherUserId);
            }
            else
            {
                var path = string.IsNullOrWhiteSpace(request.Path)
                    ? $"recordings/{session.Id}/{session.RecordingStartedAt:yyyyMMddHHmmss}.meta"
                    : request.Path;
                session.CompleteRecording(path!, request.TeacherUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
}

internal static class LiveSessionMaps
{
    public static LiveSessionDto ToDto(LiveSession session, int? occurrenceId = null) => new(
        session.Id,
        session.ClassId,
        session.Class.Title,
        session.TeacherUserId,
        session.Teacher.FullName,
        session.Status.ToString(),
        session.StartedAt,
        session.EndedAt,
        session.MaxParticipants,
        session.RoomCode,
        session.Participants.Count(p => p.IsPresent),
        session.LockJoin,
        session.WaitingRoomEnabled,
        occurrenceId,
        session.RecordingStatus.ToString(),
        session.RecordingStartedAt,
        session.RecordingEndedAt,
        session.RecordingPath,
        session.RecordingFailureReason);
}

/// <summary>P077 — simple sliding-window chat anti-spam (per session + user).</summary>
internal static class ChatRateLimiter
{
    private const int MaxMessages = 5;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
    private static readonly ConcurrentDictionary<(int SessionId, int UserId), ConcurrentQueue<long>> Buckets = new();

    public static bool TryAllow(int sessionId, int userId)
    {
        var key = (sessionId, userId);
        var queue = Buckets.GetOrAdd(key, _ => new ConcurrentQueue<long>());
        var now = DateTime.UtcNow.Ticks;
        var cutoff = DateTime.UtcNow.Subtract(Window).Ticks;

        while (queue.TryPeek(out var oldest) && oldest < cutoff)
            queue.TryDequeue(out _);

        if (queue.Count >= MaxMessages)
            return false;

        queue.Enqueue(now);
        return true;
    }

    /// <summary>Test helper — clear buckets between tests if needed.</summary>
    internal static void Reset() => Buckets.Clear();
}
