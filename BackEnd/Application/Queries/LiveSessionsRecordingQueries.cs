using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>Recordings the user may watch (teacher: their classes; director/developer: all), newest first.</summary>
public record ListSessionRecordingsQuery(int UserId, int? ClassId) : IRequest<ServiceResult<List<SessionRecordingListItemDto>>>;

public record GetSessionRecordingFileQuery(int RecordingId, int UserId) : IRequest<ServiceResult<SessionRecordingFileDto>>;
