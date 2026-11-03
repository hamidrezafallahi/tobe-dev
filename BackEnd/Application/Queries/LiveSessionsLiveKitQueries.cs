using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.LiveSessions;

public record GetMediaProviderQuery : IRequest<ServiceResult<MediaProviderDto>>;

/// <summary>A LiveKit join token for a user who is an admitted participant of an open session.</summary>
public record IssueLiveKitTokenQuery(int SessionId, int UserId) : IRequest<ServiceResult<LiveKitConnectionDto>>;
