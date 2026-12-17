using System.Collections.Concurrent;
using LanguageInstitute.Application.Common.Identity;
using System.Security.Cryptography;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Identity;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Application.Features.Surveys;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class OpenLiveSessionCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier, IClassPlanningWriteScope writes) : IRequestHandler<OpenLiveSessionCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(OpenLiveSessionCommand request, CancellationToken cancellationToken)
    {
        if (request.OccurrenceId <= 0)
            return ServiceResult<LiveSessionDto>.Failed("Occurrence is required.");

        await using var tx = await writes.BeginAsync(cancellationToken);
        var courseClass = await db.CourseClasses
            .Include(c => c.Teacher)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<LiveSessionDto>.Failed("Class not found.");
        if (courseClass.DeliveryMode == ClassDeliveryMode.InPerson)
            return ServiceResult<LiveSessionDto>.Conflict("An in-person class has no online room.");

        if (courseClass.TeacherUserId is not null
            && courseClass.TeacherUserId != request.TeacherUserId)
        {
            // Director/Developer can open on behalf of the class teacher
            var opener = await db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == request.TeacherUserId, cancellationToken);
            var roleName = opener?.Role?.Name ?? string.Empty;
            var isElevated = RoleNames.HasDirectorAccess(roleName);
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

        var previousPlan = await db.LiveSessions.AsNoTracking()
            .Where(s => s.ClassId == request.ClassId && s.Id != session.Id)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => s.AgendaItems
                .Where(a => !a.IsDeleted)
                .OrderBy(a => a.SortOrder)
                .Select(a => new { a.Title, a.Minutes })
                .ToList())
            .FirstOrDefaultAsync(cancellationToken);
        var steps = previousPlan is { Count: > 0 }
            ? previousPlan.Select(a => (a.Title, a.Minutes)).ToList()
            : LanguageInstitute.Application.Features.Classroom.ClassroomMaps.DefaultAgenda.ToList();
        session.SetAgenda(null, steps, request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);

        await tx.CommitAsync(cancellationToken);
        await tx.DisposeAsync();
        await notifier.LiveClassStartedAsync(session, courseClass);

        return ServiceResult<LiveSessionDto>.Ok(new LiveSessionDto(
            session.Id, session.ClassId, courseClass.Title, session.TeacherUserId, teacher.FullName,
            session.Status.ToString(), session.StartedAt, session.EndedAt, session.MaxParticipants,
            session.RoomCode, 0, session.LockJoin, session.WaitingRoomEnabled, occurrence.Id,
            session.RecordingStatus.ToString(), session.RecordingStartedAt, session.RecordingEndedAt,
            session.RecordingPath, session.RecordingFailureReason));
    }
}

public class CloseLiveSessionCommandHandler(IUnitOfWork db, IRecordingFileStore recordings, UserNotifier notifier) : IRequestHandler<CloseLiveSessionCommand, ServiceResult<LiveSessionDto>>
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
            var isElevated = RoleNames.HasDirectorAccess(roleName);
            if (!isElevated)
                return ServiceResult<LiveSessionDto>.Forbidden("Only the session teacher can close it.");
        }

        try
        {
            // A recording still running keeps what was uploaded up to the end of the class.
            if (session.Status == LiveSessionStatus.Open)
                await SessionRecordings.FinishOpenAsync(db, recordings, session, "Recorded until the class was closed.", request.TeacherUserId, cancellationToken);
            session.Close(request.TeacherUserId);
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex)
        {
            return ServiceResult<LiveSessionDto>.Conflict(ex.Message);
        }

        foreach (var p in session.Participants.Where(p => p.IsPresent))
            p.Leave(request.TeacherUserId);

        await db.SaveChangesAsync(cancellationToken);
        await notifier.MidcourseSurveyAsync(session.ClassId, DateTime.UtcNow);

        return ServiceResult<LiveSessionDto>.Ok(LiveSessionMaps.ToDto(session));
    }
}

public class JoinLiveSessionCommandHandler(IUnitOfWork db) : IRequestHandler<JoinLiveSessionCommand, ServiceResult<LiveSessionParticipantDto>>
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
        var hasLinkPass = session.PublicJoinToken is not null
            && session.Participants.Any(p => p.UserId == request.UserId && p.ViaPublicLink);

        if (!CanJoinAv(user, session, enrolled || hasLinkPass))
            return ServiceResult<LiveSessionParticipantDto>.Forbidden(
                "Only the class teacher, an enrolled student, or the director can join this session.");

        var isSessionTeacher = session.TeacherUserId == request.UserId
            || session.Class?.TeacherUserId == request.UserId;
        var isElevated = RoleNames.HasDirectorAccess(user.Role?.Name);
        if (session.LockJoin && !isSessionTeacher && !isElevated)
            return ServiceResult<LiveSessionParticipantDto>.Forbidden(
                "Join is locked. Only the teacher can admit participants until unlock.");

        var autoAdmit = !session.WaitingRoomEnabled || isSessionTeacher || isElevated;

        var existingPresent = session.Participants.FirstOrDefault(p => p.UserId == request.UserId && p.IsPresent);
        if (existingPresent is not null)
        {
            return ServiceResult<LiveSessionParticipantDto>.Ok(MapParticipant(existingPresent, user.FullName));
        }

        if (enrolled && user.Role?.Name == RoleNames.Student &&
            await MidcourseSurveyRelease.BlocksJoinAsync(db, session.ClassId, user.Id, cancellationToken))
            return ServiceResult<LiveSessionParticipantDto>.Conflict("Complete the midcourse survey before joining this session.");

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
            // HasAudio/HasVideo stay as they were: a mic or camera the teacher turned off stays off
            // after leave/rejoin (the student asks again); one never turned off stays allowed.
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
    /// Staff never joins AV (R06). Teacher of this class, the session opener, an actively enrolled
    /// student (or a holder of a public-link pass), or Director/Developer may join.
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
        if (RoleNames.HasDirectorAccess(role))
            return true;

        return false;
    }

    private static LiveSessionParticipantDto MapParticipant(LiveSessionParticipant p, string fullName) => new(
        p.Id, p.LiveSessionId, p.UserId, fullName, p.HasAudio, p.HasVideo, p.JoinedAt, p.LeftAt, p.IsAdmitted);
}

public class EnablePublicLinkCommandHandler(IUnitOfWork db)
    : IRequestHandler<EnablePublicLinkCommand, ServiceResult<PublicLinkDto>>
{
    public async Task<ServiceResult<PublicLinkDto>> Handle(EnablePublicLinkCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<PublicLinkDto>.NotFound("Session not found.");
        if (!await PublicLinkAccess.CanManageAsync(db, session, request.ActorUserId, cancellationToken))
            return ServiceResult<PublicLinkDto>.Forbidden("Only the session teacher can share a public link.");

        try
        {
            session.EnablePublicLink(request.ActorUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PublicLinkDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<PublicLinkDto>.Ok(new PublicLinkDto(session.Id, session.PublicJoinToken));
    }
}

public class DisablePublicLinkCommandHandler(IUnitOfWork db)
    : IRequestHandler<DisablePublicLinkCommand, ServiceResult<PublicLinkDto>>
{
    public async Task<ServiceResult<PublicLinkDto>> Handle(DisablePublicLinkCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<PublicLinkDto>.NotFound("Session not found.");
        if (!await PublicLinkAccess.CanManageAsync(db, session, request.ActorUserId, cancellationToken))
            return ServiceResult<PublicLinkDto>.Forbidden("Only the session teacher can turn the public link off.");

        session.DisablePublicLink(request.ActorUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<PublicLinkDto>.Ok(new PublicLinkDto(session.Id, null));
    }
}

public class JoinByPublicLinkCommandHandler(IUnitOfWork db)
    : IRequestHandler<JoinByPublicLinkCommand, ServiceResult<PublicLinkJoinDto>>
{
    public async Task<ServiceResult<PublicLinkJoinDto>> Handle(JoinByPublicLinkCommand request, CancellationToken cancellationToken)
    {
        var token = request.Token?.Trim() ?? string.Empty;
        if (token.Length != LiveSession.PublicTokenLength)
            return ServiceResult<PublicLinkJoinDto>.NotFound("This class link is not valid.");

        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.PublicJoinToken == token, cancellationToken);
        if (session is null || session.Status != LiveSessionStatus.Open)
            return ServiceResult<PublicLinkJoinDto>.NotFound("This class link has expired or was turned off.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<PublicLinkJoinDto>.NotFound("User not found.");
        if ((user.Role?.Name ?? string.Empty).Equals(RoleNames.Staff, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<PublicLinkJoinDto>.Forbidden("Staff accounts cannot join live classes.");

        // Members (and anyone already in the room) need no pass; the normal join rules apply to them.
        if (!session.Participants.Any(p => p.UserId == request.UserId))
        {
            db.LiveSessionParticipants.Add(LiveSessionParticipant.CreateLinkPass(session.Id, request.UserId));
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<PublicLinkJoinDto>.Ok(new PublicLinkJoinDto(session.Id));
    }
}

public class JoinAsGuestCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService) : IRequestHandler<JoinAsGuestCommand, ServiceResult<GuestJoinDto>>
{
    public async Task<ServiceResult<GuestJoinDto>> Handle(JoinAsGuestCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName) ||
            request.FirstName.Length > JoinAsGuestCommand.MaxNameLength || request.LastName.Length > JoinAsGuestCommand.MaxNameLength)
            return ServiceResult<GuestJoinDto>.Failed("Enter your first name and last name.");
        var phone = IdentityNormalizer.Phone(request.Phone, request.PhoneCountryCode);
        if (phone.State != IdentityValueState.Valid)
            return ServiceResult<GuestJoinDto>.Failed("Use a valid phone number.");

        var token = request.Token?.Trim() ?? string.Empty;
        if (token.Length != LiveSession.PublicTokenLength)
            return ServiceResult<GuestJoinDto>.NotFound("This class link is not valid.");

        var session = await db.LiveSessions
            .FirstOrDefaultAsync(s => s.PublicJoinToken == token, cancellationToken);
        if (session is null || session.Status != LiveSessionStatus.Open)
            return ServiceResult<GuestJoinDto>.NotFound("This class link has expired or was turned off.");
        // Checked here too so a locked room does not leave behind an account that can never get in.
        if (session.LockJoin)
            return ServiceResult<GuestJoinDto>.Forbidden(
                "Join is locked. Only the teacher can admit participants until unlock.");

        var guestRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Guest, cancellationToken);
        if (guestRole is null)
            return ServiceResult<GuestJoinDto>.Failed("Guest role is not configured.");

        // No one knows this address or password: the account is reachable only through the tokens below.
        var user = User.Create(
            $"guest-{Guid.NewGuid():N}@guest.invalid", "temp", request.FirstName, request.LastName, guestRole.Id,
            phone.Canonical!, isForeignNational: request.IsForeignNational);
        user.SetPasswordHash(passwordHasher.HashPassword(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        db.LiveSessionParticipants.Add(LiveSessionParticipant.CreateLinkPass(session.Id, user.Id));
        var tokens = await TokenHelper.IssueTokensAsync(db, jwtService, user, guestRole.Name, cancellationToken);

        return ServiceResult<GuestJoinDto>.Ok(new GuestJoinDto(
            session.Id, tokens.AccessToken, tokens.RefreshToken, tokens.AccessTokenExpiresAt));
    }
}

internal static class PublicLinkAccess
{
    /// <summary>Session or class teacher, or Director/Developer.</summary>
    public static async Task<bool> CanManageAsync(IUnitOfWork db, LiveSession session, int userId, CancellationToken ct)
    {
        if (session.TeacherUserId == userId || session.Class?.TeacherUserId == userId)
            return true;
        var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId, ct);
        return RoleNames.HasDirectorAccess(user?.Role?.Name);
    }
}

public class LeaveLiveSessionCommandHandler(IUnitOfWork db) : IRequestHandler<LeaveLiveSessionCommand, ServiceResult<object>>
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

public class SetParticipantMediaCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetParticipantMediaCommand, ServiceResult<LiveSessionParticipantDto>>
{
    public async Task<ServiceResult<LiveSessionParticipantDto>> Handle(SetParticipantMediaCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Session not found.");
        if (session.TeacherUserId != request.TeacherUserId
            && session.Class?.TeacherUserId != request.TeacherUserId)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Only the teacher can change media permissions.");

        var participant = await db.LiveSessionParticipants
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.LiveSessionId == request.SessionId && p.UserId == request.UserId && p.LeftAt == null, cancellationToken);
        if (participant is null)
            return ServiceResult<LiveSessionParticipantDto>.Failed("Participant not found.");

        participant.SetMediaPermission(request.HasAudio, request.HasVideo, request.TeacherUserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LiveSessionParticipantDto>.Ok(new LiveSessionParticipantDto(
            participant.Id, participant.LiveSessionId, participant.UserId, (participant.User.FirstName + " " + participant.User.LastName),
            participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt,
            participant.IsAdmitted));
    }
}

public class KickParticipantCommandHandler(IUnitOfWork db, IAuditLogWriter auditLog)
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

public class SetSessionLockJoinCommandHandler(IUnitOfWork db)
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

public class SetSessionWaitingRoomCommandHandler(IUnitOfWork db)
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

public class AdmitWaitingParticipantCommandHandler(IUnitOfWork db)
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
                participant.Id, participant.LiveSessionId, participant.UserId, (participant.User.FirstName + " " + participant.User.LastName),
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
            participant.Id, participant.LiveSessionId, participant.UserId, (participant.User.FirstName + " " + participant.User.LastName),
            participant.HasAudio, participant.HasVideo, participant.JoinedAt, participant.LeftAt,
            participant.IsAdmitted));
    }
}

public class DenyWaitingParticipantCommandHandler(IUnitOfWork db)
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

public class SetHandRaisedCommandHandler(IUnitOfWork db)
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

public class SaveChatMessageCommandHandler(IUnitOfWork db) : IRequestHandler<SaveChatMessageCommand, ServiceResult<ChatMessageDto>>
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

public class HideChatMessageCommandHandler(IUnitOfWork db)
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
            message.Id, message.LiveSessionId, message.UserId, (message.User.FirstName + " " + message.User.LastName), message.Body,
            message.SentAt, message.IsHidden));
    }
}

public class DeleteChatMessageCommandHandler(IUnitOfWork db)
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

public class StartSessionRecordingCommandHandler(IUnitOfWork db)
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

public class StopSessionRecordingCommandHandler(IUnitOfWork db)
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


