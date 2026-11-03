using Common;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class GetMediaProviderQueryHandler(IMediaProviderResolver provider)
    : IRequestHandler<GetMediaProviderQuery, ServiceResult<MediaProviderDto>>
{
    public Task<ServiceResult<MediaProviderDto>> Handle(GetMediaProviderQuery request, CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<MediaProviderDto>.Ok(new MediaProviderDto(provider.Current)));
}

/// <summary>
/// The backend stays the authority for who may enter a class: a token is only issued to a user who already
/// passed the classroom join (JoinRoom → JoinLiveSessionCommand) and is still present, admitted and not kicked
/// in an open session, and whose class membership still holds. The client cannot pick the room, its identity
/// or its rights.
/// </summary>
public class IssueLiveKitTokenQueryHandler(
    IUnitOfWork db,
    IMediaProviderResolver provider,
    IOptions<LiveKitOptions> options,
    ILiveKitTokenFactory tokens)
    : IRequestHandler<IssueLiveKitTokenQuery, ServiceResult<LiveKitConnectionDto>>
{
    public async Task<ServiceResult<LiveKitConnectionDto>> Handle(IssueLiveKitTokenQuery request, CancellationToken cancellationToken)
    {
        if (!provider.LiveKitEnabled)
            return ServiceResult<LiveKitConnectionDto>.Conflict("LiveKit media is not enabled.");

        var session = await db.LiveSessions.AsNoTracking()
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<LiveKitConnectionDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<LiveKitConnectionDto>.Conflict("Session is closed.");

        var user = await db.Users.AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<LiveKitConnectionDto>.NotFound("User not found.");

        var rows = await db.LiveSessionParticipants.AsNoTracking()
            .Where(p => p.LiveSessionId == session.Id && p.UserId == request.UserId)
            .ToListAsync(cancellationToken);
        var participant = rows.FirstOrDefault(p => p.IsPresent);
        if (participant is null || participant.IsKicked)
            return ServiceResult<LiveKitConnectionDto>.Forbidden("Join the class before connecting to its media.");
        if (!participant.IsAdmitted)
            return ServiceResult<LiveKitConnectionDto>.Forbidden("Waiting for teacher admission.");

        // Membership is checked again, not only taken from the participant row: an enrollment cancelled or a
        // public link turned off since the join must not keep handing out media tokens.
        var enrolled = await db.ClassEnrollments.AsNoTracking().AnyAsync(
            e => e.ClassId == session.ClassId
                 && e.StudentUserId == request.UserId
                 && e.Status == EnrollmentStatus.Active,
            cancellationToken);
        var hasLinkPass = session.PublicJoinToken is not null && rows.Any(p => p.ViaPublicLink);
        if (!JoinLiveSessionCommandHandler.CanJoinAv(user, session, enrolled || hasLinkPass))
            return ServiceResult<LiveKitConnectionDto>.Forbidden(
                "Only the class teacher, an enrolled student, or the director can join this session.");

        var settings = options.Value;
        var grant = LiveKitGrant.For(
            LiveKitNaming.IsModerator(session, request.UserId, user.Role?.Name),
            participant.HasAudio,
            participant.HasVideo);
        var room = LiveKitNaming.RoomName(settings, session.Id);
        var identity = LiveKitNaming.ParticipantIdentity(settings, session.Id, request.UserId);
        // The numeric user id is what the classroom roster (SignalR) already shows every participant;
        // the client uses it to put LiveKit tracks on the right tile. Names stay out of LiveKit.
        var attributes = new Dictionary<string, string> { ["uid"] = request.UserId.ToString() };
        var token = tokens.CreateParticipantToken(room, identity, attributes, grant);

        return ServiceResult<LiveKitConnectionDto>.Ok(new LiveKitConnectionDto(
            settings.Url,
            token.Token,
            room,
            identity,
            token.ExpiresAtUtc,
            grant.CanPublish,
            grant.CanPublishSources));
    }
}
