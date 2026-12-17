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

public record CloseLiveSessionCommand(int SessionId, int TeacherUserId) : IRequest<ServiceResult<LiveSessionDto>>;

public record JoinLiveSessionCommand(int SessionId, int UserId) : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public record LeaveLiveSessionCommand(int SessionId, int UserId) : IRequest<ServiceResult<object>>;

/// <summary>Create (or return the existing) public link of an open session. Teacher or director.</summary>
public record EnablePublicLinkCommand(int SessionId, int ActorUserId) : IRequest<ServiceResult<PublicLinkDto>>;

public record DisablePublicLinkCommand(int SessionId, int ActorUserId) : IRequest<ServiceResult<PublicLinkDto>>;

/// <summary>Visitor opened /join/{token}: give them a pass to the session it points to.</summary>
public record JoinByPublicLinkCommand(string Token, int UserId) : IRequest<ServiceResult<PublicLinkJoinDto>>;

/// <summary>Public link without an account: make a guest account with this name and give it a pass to the session.</summary>
public record JoinAsGuestCommand(string Token, string FirstName, string LastName, string Phone,
    bool IsForeignNational, string? PhoneCountryCode = null) : IRequest<ServiceResult<GuestJoinDto>>
{
    public const int MaxNameLength = 60;
}

public record SetParticipantMediaCommand(int SessionId, int TeacherUserId, int UserId, bool HasAudio, bool HasVideo)
    : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public record KickParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<object>>;

public record SetSessionLockJoinCommand(int SessionId, int TeacherUserId, bool LockJoin)
    : IRequest<ServiceResult<LiveSessionDto>>;

public record SetSessionWaitingRoomCommand(int SessionId, int TeacherUserId, bool Enabled)
    : IRequest<ServiceResult<LiveSessionDto>>;

public record AdmitWaitingParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<LiveSessionParticipantDto>>;

public record DenyWaitingParticipantCommand(int SessionId, int TeacherUserId, int TargetUserId)
    : IRequest<ServiceResult<object>>;

public record SetHandRaisedCommand(int SessionId, int ActorUserId, int TargetUserId, bool Raised, bool ActorIsTeacher)
    : IRequest<ServiceResult<object>>;

public record SaveChatMessageCommand(int SessionId, int UserId, string Body) : IRequest<ServiceResult<ChatMessageDto>>;

public record HideChatMessageCommand(int SessionId, int TeacherUserId, int MessageId)
    : IRequest<ServiceResult<ChatMessageDto>>;

public record DeleteChatMessageCommand(int SessionId, int TeacherUserId, int MessageId)
    : IRequest<ServiceResult<object>>;

public record StartSessionRecordingCommand(int SessionId, int TeacherUserId)
    : IRequest<ServiceResult<LiveSessionDto>>;

public record StopSessionRecordingCommand(
    int SessionId,
    int TeacherUserId,
    bool Failed,
    string? Path,
    string? FailureReason)
    : IRequest<ServiceResult<LiveSessionDto>>;

