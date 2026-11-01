using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Classroom;

public record GetSessionGrammarQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<List<SessionGrammarDto>>>;

/// <summary>The caller's "My grammar" list, newest first.</summary>
public record GetGrammarBankQuery(int CurrentUserId) : IRequest<ServiceResult<List<StudentGrammarDto>>>;

/// <summary>Full text and practice of a lesson in the caller's list (drafts pinned in class included).</summary>
public record GetGrammarBankLessonQuery(int CurrentUserId, int Id) : IRequest<ServiceResult<GrammarLessonDto>>;
