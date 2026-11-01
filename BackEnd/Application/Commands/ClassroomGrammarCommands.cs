using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Classroom;

/// <summary>Teacher pins a saved grammar lesson for the room; students in the room get it in "My grammar".</summary>
public record PinSessionGrammarCommand(int SessionId, int CurrentUserId, int GrammarLessonId)
    : IRequest<ServiceResult<PinnedGrammarResultDto>>;

public record PinnedGrammarResultDto(SessionGrammarDto Grammar, IReadOnlyList<int> AutoSavedForUserIds);

public record UnpinSessionGrammarCommand(int SessionId, int CurrentUserId, int GrammarItemId)
    : IRequest<ServiceResult<object>>;

/// <summary>Save one pinned lesson (GrammarItemId set) or every lesson pinned in a session into the caller's "My grammar".</summary>
public record SaveSessionGrammarCommand(int CurrentUserId, int SessionId, int? GrammarItemId)
    : IRequest<ServiceResult<GrammarSaveResultDto>>;

public record DeleteStudentGrammarCommand(int CurrentUserId, int Id) : IRequest<ServiceResult<object>>;
