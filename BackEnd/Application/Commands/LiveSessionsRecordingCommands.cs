using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>Teacher starts recording the class (their own view); <paramref name="MimeType"/> is what the browser records.</summary>
public record StartRecordingFileCommand(int SessionId, int UserId, string? MimeType)
    : IRequest<ServiceResult<SessionRecordingChangeDto>>;

/// <summary>One recorded part, written at <paramref name="Offset"/> (its start in the file).</summary>
public record AppendRecordingChunkCommand(int SessionId, int RecordingId, int UserId, long Offset, Stream Content)
    : IRequest<ServiceResult<SessionRecordingChunkDto>>;

/// <summary>The recorder stopped; <paramref name="Note"/> is set when it stopped because of a problem.</summary>
public record FinishRecordingFileCommand(int SessionId, int RecordingId, int UserId, int DurationSeconds, string? Note)
    : IRequest<ServiceResult<SessionRecordingChangeDto>>;

public record DeleteSessionRecordingCommand(int RecordingId, int UserId) : IRequest<ServiceResult<object>>;
